using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Application;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal sealed partial class StaffIdentity
{
    public Task<ManagerRecovery> BootstrapAsync(string name, string username, string password, string confirmation, CancellationToken stop) =>
        WriteAsync(async () =>
        {
            await DemandUninitializedAsync(stop);
            var grant = await _db.Set<StoreSetupGrant>().FindAsync([StoreSetupGrant.SingletonId], stop);
            grant?.Consume(Now);
            return await CreateManagerAsync(name, username, password, confirmation, stop);
        }, stop);

    private async Task<ManagerRecovery> CreateManagerAsync(string name, string username, string password, string confirmation, CancellationToken stop)
    {
        if (!IdentityInput.ValidName(name) || IdentityInput.NormalizeUsername(username) is not string normalized)
            throw StaffFailure.Invalid("Ad soyad veya kullanıcı adı geçersiz.");
        ValidateNewPassword(password, confirmation);

        await RequireUniqueUsernameAsync(normalized, stop);
        var owner = NewUser(name, username, normalized, null, password);
        owner.AssignRole(StaffRules.Manager);
        owner.SetStatus(AccountStatus.Active);
        _db.Add(owner);
        await _db.SaveChangesAsync(stop);
        var authority = new StoreAuthority();
        _db.Add(authority);
        var recovery = SetRecovery(authority, owner.Id);
        Audit("manager-established-by-operator", null, owner.Id);
        await _db.SaveChangesAsync(stop);
        await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT sfi_v3.repair_pending_staff_notices({owner.Id})", stop);
        return recovery;
    }

    public async Task<ManagerRecovery> RecoverAsync(string username, string code, string password, string confirmation, CancellationToken stop)
    {
        ValidateNewPassword(password, confirmation);
        var normalized = IdentityInput.NormalizeUsername(username);
        if (normalized is null || !StaffToken.IsValid(code))
            throw InvalidCredentials();

        return await WriteAsync(async () =>
        {
            var authority = await AuthorityAsync(stop);
            var owner = await _db.Set<User>().FindAsync([authority.ManagerUserId], stop);
            if (owner?.NormalizedUsername != normalized || owner.RoleId != StaffRules.Manager || owner.Status != AccountStatus.Active ||
                authority.RecoveryExpiresAt is not DateTimeOffset expiresAt || expiresAt <= Now || !StaffToken.Matches(authority.RecoveryHash, code))
                throw InvalidCredentials();

            owner.SetPasswordHash(_passwords.HashPassword(owner, password), invalidateSessions: true);
            await RevokeSessionsAsync(owner.Id, stop);
            await CancelTransfersAsync(stop);
            var recovery = SetRecovery(authority, owner.Id);
            Audit("manager-recovered-by-operator", owner.Id, owner.Id);
            return recovery;
        }, stop);
    }

    public async Task<ManagerRecovery> RotateRecoveryAsync(string username, string password, CancellationToken stop)
    {
        var normalized = IdentityInput.NormalizeUsername(username);
        return await WriteAsync(async () =>
        {
            var authority = await AuthorityAsync(stop);
            var owner = await _db.Set<User>().FindAsync([authority.ManagerUserId], stop);
            if (owner is null || owner.NormalizedUsername != normalized || owner.RoleId != StaffRules.Manager || owner.Status != AccountStatus.Active)
                throw InvalidCredentials();

            VerifyPassword(owner, password);
            Audit("manager-recovery-rotated-by-operator", owner.Id, owner.Id);
            return SetRecovery(authority, owner.Id);
        }, stop);
    }

    public async Task<ManagerTransfer> StartTransferAsync(string hash, StartManagerTransfer input, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            actor.DemandOwner();
            VerifyPassword(actor.User, input.CurrentPassword);
            var successor = await RequireManagedEmployeeAsync(actor, input.UserId, stop);
            if (successor.Status != AccountStatus.Active)
                throw StaffFailure.Invalid("Yalnızca aktif bir çalışan mağaza yönetimini devralabilir.");

            await CancelTransfersAsync(stop);
            var code = StaffToken.Create();
            var expires = Now.AddMinutes(15);
            _db.Add(new AuthorityTransfer
            {
                FromUserId = actor.User.Id, ToUserId = successor.Id, CodeHash = StaffToken.Hash(code), ExpiresAt = expires
            });
            Audit("manager-transfer-started", actor.User.Id, successor.Id);
            return new ManagerTransfer(code, expires);
        }, stop);

    public async Task<ManagerRecovery> AcceptTransferAsync(string hash, AcceptManagerTransfer input, CancellationToken stop)
    {
        if (!StaffToken.IsValid(input.Code))
            throw StaffFailure.Invalid("Devir kodu geçersiz.");

        return await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(hash, stop);
            if (actor.IsOwner)
                throw StaffFailure.Denied();

            VerifyPassword(actor.User, input.CurrentPassword);
            var authority = await AuthorityAsync(stop);
            var codeHash = StaffToken.Hash(input.Code);
            var now = Now;
            var transfer = await _db.Set<AuthorityTransfer>().SingleOrDefaultAsync(t => t.CodeHash == codeHash &&
                t.CancelledAt == null && t.CompletedAt == null && t.ExpiresAt > now &&
                t.ToUserId == actor.User.Id && t.FromUserId == authority.ManagerUserId, stop)
                ?? throw StaffFailure.Denied();
            var oldOwner = await _db.Set<User>().FindAsync([authority.ManagerUserId], stop)
                ?? throw StaffFailure.Conflict("Yönetici kaydı bulunamadı.");

            oldOwner.AssignRole(StaffRules.Assistant);
            oldOwner.SetStatus(AccountStatus.Suspended);
            // The partial unique index is immediate. The pointer check is deferred until commit.
            await _db.SaveChangesAsync(stop);
            actor.User.AssignRole(StaffRules.Manager);
            var recovery = SetRecovery(authority, actor.User.Id);
            transfer.CompletedAt = now;
            await RevokeSessionsAsync(oldOwner.Id, stop);
            await RevokeSessionsAsync(actor.User.Id, stop);
            await _db.Set<UserPermission>().Where(grant => grant.RevokedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(grant => grant.RevokedAt, now), stop);
            Audit("manager-transferred", actor.User.Id, oldOwner.Id);
            await _db.SaveChangesAsync(stop);
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT sfi_v3.repair_pending_staff_notices({actor.User.Id})", stop);
            return recovery;
        }, stop);
    }

    private async Task<StoreAuthority> AuthorityAsync(CancellationToken stop) =>
        await _db.Set<StoreAuthority>().SingleOrDefaultAsync(a => a.Id == StoreAuthority.SingletonId, stop)
        ?? throw StaffFailure.Conflict("Mağaza yöneticisi henüz oluşturulmadı.");

    private ManagerRecovery SetRecovery(StoreAuthority authority, int ownerId)
    {
        var code = StaffToken.Create();
        var expiration = Now + StaffRules.RecoveryLifetime;
        authority.Appoint(ownerId, StaffToken.Hash(code), expiration);
        return new ManagerRecovery(code, expiration);
    }

    private Task<int> CancelTransfersAsync(CancellationToken stop)
    {
        var now = Now;
        return _db.Set<AuthorityTransfer>().Where(item => item.CancelledAt == null && item.CompletedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(item => item.CancelledAt, now), stop);
    }
}
