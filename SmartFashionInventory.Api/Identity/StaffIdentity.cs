using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Application;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal sealed partial class StaffIdentity
{
    private readonly InventoryDbContext _db;
    private readonly IPasswordHasher<User> _passwords;
    private readonly UnknownStaffPassword _unknown;
    private readonly TimeProvider _clock;

    public StaffIdentity(InventoryDbContext database, IPasswordHasher<User> passwords, UnknownStaffPassword unknown, TimeProvider clock)
    {
        _db = database;
        _passwords = passwords;
        _unknown = unknown;
        _clock = clock;
    }

    private DateTimeOffset Now => _clock.GetUtcNow();

    public async Task<RegistrationOptions> OptionsAsync(CancellationToken stop)
    {
        await DemandRegistrationReadyAsync(stop);
        var roles = StoreRoles.All.Where(item => item.Id != StaffRules.Manager).Select(item => StaffRules.Role(item.Id)).ToArray();
        var locations = await _db.Set<InventoryLocation>().AsNoTracking().OrderBy(item => item.Name).ToListAsync(stop);
        return new RegistrationOptions(roles, locations.Select(StaffRules.Location).ToArray());
    }

    public async Task RegisterAsync(RegisterEmployee input, CancellationToken stop)
    {
        await WriteAsync(async () =>
        {
            await DemandRegistrationReadyAsync(stop);
            var normalized = IdentityInput.NormalizeUsername(input.Username);
            if (normalized is null || !IdentityInput.ValidName(input.DisplayName) || !IdentityInput.ValidEmail(input.WorkEmail))
                throw StaffFailure.Invalid("Ad soyad, kullanıcı adı veya iş e-postası geçersiz.");

            ValidateNewPassword(input.Password, input.PasswordConfirmation);
            if (!StaffRules.IsEmployeeRole(input.RequestedRoleId))
                throw StaffFailure.Invalid("Geçerli bir personel görevi seçin.");
            var user = NewUser(input.DisplayName, input.Username, normalized, input.WorkEmail, input.Password);
            await RequireLocationsAsync(input.RequestedRoleId, [input.RequestedLocationId], stop);
            await RequireUniqueUsernameAsync(normalized, stop);
            _db.Add(user);
            await _db.SaveChangesAsync(stop);
            _db.Add(new EmployeeRequest
            {
                ApplicantUserId = user.Id, RequestedRoleId = input.RequestedRoleId,
                RequestedLocationId = input.RequestedLocationId, RequestedAt = Now
            });
            Audit("account-requested", user.Id, user.Id, input.RequestedLocationId);
            return true;
        }, stop);
    }

    public async Task<StaffSession> LoginAsync(StaffLogin input, bool management, CancellationToken stop)
    {
        var normalized = IdentityInput.NormalizeUsername(input.Username);
        if (normalized is null || !PasswordInput(input.Password))
            throw InvalidCredentials();

        var result = await WriteAsync(async () =>
        {
            var user = await _db.Set<User>().SingleOrDefaultAsync(item => item.NormalizedUsername == normalized, stop);
            var verdict = user is null || user.LockExpiresAt > Now
                ? _unknown.Verify(input.Password)
                : _passwords.VerifyHashedPassword(user, user.PasswordHash, input.Password);
            if (user is null || user.LockExpiresAt > Now)
                return (Ticket: (StaffSession?)null, Error: InvalidCredentials());

            if (verdict == PasswordVerificationResult.Failed)
            {
                user.RecordInvalidPassword(Now);
                return (Ticket: (StaffSession?)null, Error: InvalidCredentials());
            }

            if ((user.RoleId == StaffRules.Manager) != management)
                return (Ticket: (StaffSession?)null, Error: InvalidCredentials());

            if (user.Status != AccountStatus.Active)
            {
                return (Ticket: (StaffSession?)null, Error: new StaffFailure(403, "account_inactive", user.Status switch
                {
                    AccountStatus.Pending => "Hesabınız onay bekliyor.",
                    AccountStatus.Rejected => "Hesap başvurunuz reddedildi.",
                    _ => "Hesabınız askıya alındı."
                }));
            }

            var actor = await LoadActorAsync(user.Id, stop);
            if (actor is null)
                return (Ticket: (StaffSession?)null, Error: InvalidCredentials());

            user.ResetSignInFailures();
            if (verdict == PasswordVerificationResult.SuccessRehashNeeded)
                user.SetPasswordHash(_passwords.HashPassword(user, input.Password), invalidateSessions: false);

            var now = Now;
            var access = StaffToken.Create();
            var session = new UserSession
            {
                UserId = user.Id, SecurityStamp = user.SecurityStamp, AccessHash = StaffToken.Hash(access),
                AccessExpiresAt = now + StaffRules.AccessLifetime, HardExpiresAt = now + StaffRules.SessionLifetime
            };
            _db.Add(session);
            Audit(management ? "management-login" : "personnel-login", user.Id, user.Id);
            return (Ticket: (StaffSession?)Issue(session, access, actor.Profile, now), Error: (StaffFailure?)null);
        }, stop);
        return result.Ticket ?? throw result.Error!;
    }

    public async Task<StaffSession> RefreshAsync(RefreshStaffSession input, CancellationToken stop)
    {
        if (!StaffToken.IsValid(input.RefreshToken))
            throw StaffFailure.Unauthenticated();

        var refreshed = await WriteAsync(async () =>
        {
            var hash = StaffToken.Hash(input.RefreshToken);
            var current = await _db.Set<SessionRefresh>().FindAsync([hash], stop);
            if (current is null)
                return null;

            var session = await _db.Set<UserSession>().FindAsync([current.SessionId], stop);
            var now = Now;
            if (session is null || session.RevokedAt is not null || session.HardExpiresAt <= now)
                return null;

            if (current.UsedAt is not null)
            {
                session.Revoke(now);
                Audit("refresh-reuse", session.UserId, session.UserId);
                return null;
            }

            if (current.ExpiresAt <= now)
                return null;

            var actor = await LoadActorAsync(session.UserId, stop);
            if (actor is null || actor.User.SecurityStamp != session.SecurityStamp)
                return null;

            current.Consume(now);
            var access = StaffToken.Create();
            session.AccessHash = StaffToken.Hash(access);
            session.AccessExpiresAt = Earlier(now + StaffRules.AccessLifetime, session.HardExpiresAt);
            return Issue(session, access, actor.Profile, now);
        }, stop);
        return refreshed ?? throw StaffFailure.Unauthenticated();
    }

    public async Task LogoutAsync(string accessHash, CancellationToken stop) =>
        await WriteAsync(async () =>
        {
            var (session, actor) = await RequireSessionAsync(accessHash, stop);
            session.Revoke(Now);
            Audit("logout", actor.User.Id, actor.User.Id);
            return true;
        }, stop);

    public async Task ChangePasswordAsync(string accessHash, ChangeStaffPassword input, CancellationToken stop)
    {
        ValidateNewPassword(input.NewPassword, input.PasswordConfirmation);
        await WriteAsync(async () =>
        {
            var (_, actor) = await RequireSessionAsync(accessHash, stop);
            VerifyPassword(actor.User, input.CurrentPassword);
            actor.User.SetPasswordHash(_passwords.HashPassword(actor.User, input.NewPassword), invalidateSessions: true);
            await RevokeSessionsAsync(actor.User.Id, stop);
            Audit("password-changed", actor.User.Id, actor.User.Id);
            return true;
        }, stop);
    }

    public async Task<StaffProfile> ProfileAsync(string accessHash, CancellationToken stop) =>
        (await RequireSessionAsync(accessHash, stop)).Actor.Profile;

    internal async Task<bool> ValidAccessAsync(string accessHash, CancellationToken stop) =>
        await ActiveSessionAsync(accessHash, stop) is not null;

    private async Task<UserSession?> ActiveSessionAsync(string hash, CancellationToken stop)
    {
        var now = Now;
        return await (from session in _db.Set<UserSession>()
                      join user in _db.Set<User>() on session.UserId equals user.Id
                      where session.AccessHash == hash && session.RevokedAt == null
                          && session.AccessExpiresAt > now && session.HardExpiresAt > now
                          && session.SecurityStamp == user.SecurityStamp
                          && user.Status == AccountStatus.Active && user.RoleId != null
                          && (user.RoleId != StaffRules.Manager || _db.Set<StoreAuthority>().Any(a => a.ManagerUserId == user.Id))
                      select session).SingleOrDefaultAsync(stop);
    }

    internal async Task<StaffActor> InventoryActorAsync(string hash, CancellationToken stop) =>
        (await RequireSessionAsync(hash, stop)).Actor;

    internal Task<T> InventoryWriteAsync<T>(string hash, Func<StaffActor, Task<T>> action, CancellationToken stop) =>
        WriteAsync(async () =>
        {
            // Re-read tracked identity after the lock so a concurrent role or session change takes effect.
            _db.ChangeTracker.Clear();
            return await action(await InventoryActorAsync(hash, stop));
        }, stop);

    private async Task<(UserSession Session, StaffActor Actor)> RequireSessionAsync(string hash, CancellationToken stop)
    {
        var session = await ActiveSessionAsync(hash, stop) ?? throw StaffFailure.Unauthenticated();
        var actor = await LoadActorAsync(session.UserId, stop) ?? throw StaffFailure.Unauthenticated();
        return (session, actor);
    }

    internal async Task<StaffActor?> LoadActorAsync(int userId, CancellationToken stop)
    {
        var user = await _db.Set<User>().FindAsync([userId], stop);
        if (user?.Status != AccountStatus.Active || user.RoleId is not int roleId)
            return null;

        var isOwner = roleId == StaffRules.Manager &&
            await _db.Set<StoreAuthority>().AnyAsync(a => a.ManagerUserId == userId, stop);
        if (roleId == StaffRules.Manager && !isOwner)
            return null;

        var locations = await _db.Set<InventoryLocation>().AsNoTracking()
            .Where(location => isOwner || _db.Set<UserLocationAssignment>().Any(a => a.UserId == userId && a.LocationId == location.Id))
            .OrderBy(location => location.Name).ToListAsync(stop);
        var basePermissions = await (from link in _db.Set<RolePermission>()
                                     join permission in _db.Set<Permission>() on link.PermissionId equals permission.Id
                                     where link.RoleId == roleId && (isOwner || !permission.OwnerOnly)
                                     select permission.Code).ToListAsync(stop);
        var locationIds = locations.Select(item => item.Id).ToArray();
        var now = Now;
        var grants = roleId == StaffRules.Assistant
            ? await (from grant in _db.Set<UserPermission>()
                     join permission in _db.Set<Permission>() on grant.PermissionId equals permission.Id
                     where grant.UserId == userId && grant.RevokedAt == null && grant.GrantedAt <= now
                         && (grant.ExpiresAt == null || grant.ExpiresAt > now) && grant.LocationId != null
                         && locationIds.Contains(grant.LocationId.Value) && permission.Delegable && !permission.OwnerOnly
                         && _db.Set<StoreAuthority>().Any(authority => authority.ManagerUserId == grant.GrantedByUserId)
                     select new StaffGrant(permission.Code, grant.LocationId!.Value)).ToArrayAsync(stop)
            : [];
        var profile = new StaffProfile(user.Id, user.DisplayName, StaffRules.Role(roleId),
            locations.Select(StaffRules.Location).ToArray(), basePermissions.Concat(grants.Select(g => g.Code)).Distinct().Order().ToArray());
        return new StaffActor(user, profile, basePermissions.ToHashSet(StringComparer.Ordinal), grants);
    }

    private StaffSession Issue(UserSession session, string access, StaffProfile profile, DateTimeOffset now)
    {
        var refresh = StaffToken.Create();
        _db.Add(new SessionRefresh
        {
            Hash = StaffToken.Hash(refresh), SessionId = session.Id,
            ExpiresAt = Earlier(now + StaffRules.RefreshLifetime, session.HardExpiresAt)
        });
        return new StaffSession(access, session.AccessExpiresAt, refresh, profile);
    }

    private async Task<T> WriteAsync<T>(Func<Task<T>> work, CancellationToken stop)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(stop);
        // Serialize identity writes, including session rotations and role/location changes.
        await _db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(2751482, 2)", stop);
        var result = await work();
        await _db.SaveChangesAsync(stop);
        await transaction.CommitAsync(stop);
        return result;
    }

    private Task<int> RevokeSessionsAsync(int userId, CancellationToken stop)
    {
        var now = Now;
        return _db.Set<UserSession>().Where(s => s.UserId == userId && s.RevokedAt == null)
            .ExecuteUpdateAsync(updates => updates.SetProperty(s => s.RevokedAt, now), stop);
    }

    private User NewUser(string displayName, string username, string normalized, string? email, string password)
    {
        var user = new User
        {
            DisplayName = displayName.Trim(), Username = username.Trim(), NormalizedUsername = normalized,
            WorkEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim()
        };
        user.SetPasswordHash(_passwords.HashPassword(user, password), invalidateSessions: false);
        return user;
    }

    private async Task RequireUniqueUsernameAsync(string normalized, CancellationToken stop)
    {
        if (await _db.Set<User>().AnyAsync(user => user.NormalizedUsername == normalized, stop))
            throw StaffFailure.Conflict("Bu kullanıcı adı zaten kullanılıyor.");
    }

    private static void ValidateNewPassword(string? password, string? confirmation)
    {
        if (!IdentityInput.ValidNewPassword(password) || !string.Equals(password, confirmation, StringComparison.Ordinal))
            throw StaffFailure.Invalid("Parola 12–128 karakter olmalı ve tekrarıyla eşleşmelidir.");
    }

    private void VerifyPassword(User user, string? password)
    {
        if (!PasswordInput(password) || user.LockExpiresAt > Now ||
            _passwords.VerifyHashedPassword(user, user.PasswordHash, password!) == PasswordVerificationResult.Failed)
            throw InvalidCredentials();
    }

    private static bool PasswordInput(string? password) => password is { Length: >= 1 and <= 128 };

    private static StaffFailure InvalidCredentials() =>
        new(401, "invalid_credentials", "Kullanıcı adı veya parola hatalı.");

    private void Audit(string action, int? actorId, int targetId, int? locationId = null) =>
        _db.Add(new AuditLog
        {
            Action = action, ActorUserId = actorId, LocationId = locationId, OccurredAt = Now,
            Reference = $"identity:{targetId}"
        });

    private static DateTimeOffset Earlier(DateTimeOffset first, DateTimeOffset second) => first < second ? first : second;
}

internal sealed class UnknownStaffPassword
{
    private readonly IPasswordHasher<User> _hasher;
    private readonly User _decoy = new() { Username = "decoy", NormalizedUsername = "DECOY", DisplayName = "Decoy" };
    private readonly string _hash;

    public UnknownStaffPassword(IPasswordHasher<User> hasher)
    {
        _hasher = hasher;
        _hash = hasher.HashPassword(_decoy, StaffToken.Create());
    }

    internal PasswordVerificationResult Verify(string password) => _hasher.VerifyHashedPassword(_decoy, _hash, password);
}

internal sealed record StaffGrant(string Code, int LocationId);

internal sealed record StaffActor(User User, StaffProfile Profile, HashSet<string> BasePermissions, StaffGrant[] Delegations)
{
    internal bool IsOwner => Profile.Role.Id == StaffRules.Manager;

    internal void DemandOwner()
    {
        if (!IsOwner)
            throw StaffFailure.Denied();
    }

    internal int[] Scope(string permission)
    {
        if (!Profile.Permissions.Contains(permission, StringComparer.Ordinal))
            throw StaffFailure.Denied();

        if (BasePermissions.Contains(permission))
            return Profile.Locations.Select(location => location.Id).ToArray();

        return Delegations.Where(grant => grant.Code == permission).Select(grant => grant.LocationId).ToArray();
    }

    internal void Demand(string permission, int? locationId)
    {
        var scope = Scope(permission);
        if (!IsOwner && (locationId is null || !scope.Contains(locationId.Value)))
            throw StaffFailure.Denied();
    }
}
