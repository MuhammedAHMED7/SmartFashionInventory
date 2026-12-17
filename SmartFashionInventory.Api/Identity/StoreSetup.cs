using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Inventory;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Application;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal sealed partial class StaffIdentity
{
    internal async Task<StoreStatus> SetupStatusAsync(CancellationToken stop)
    {
        string state;
        try
        {
            state = await _db.Database.SqlQuery<string>($"""
                SELECT CASE
                  WHEN to_regclass('sfi_v3."StoreSettings"') IS NULL THEN 'migration-required'
                  WHEN NOT EXISTS (SELECT 1 FROM sfi_v3."StoreAuthority")
                    AND NOT EXISTS (SELECT 1 FROM sfi_v3."Users" WHERE "RoleId" = {StaffRules.Manager})
                    THEN {StoreSetupState.Required}
                  WHEN EXISTS (SELECT 1 FROM sfi_v3."StoreAuthority" a JOIN sfi_v3."Users" u ON a."ManagerUserId"=u."Id"
                    WHERE a."Id" = {StoreAuthority.SingletonId} AND u."RoleId" = {StaffRules.Manager} AND u."Status" = {(int)AccountStatus.Active})
                    THEN {StoreSetupState.Ready}
                  ELSE {StoreSetupState.RecoveryRequired}
                END AS "Value"
                """).SingleAsync(stop);
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState is "42P01" or "42501")
        {
            state = "migration-required";
        }
        if (state == "migration-required")
            throw new StaffFailure(503, "database_unavailable", "Mağaza veritabanı henüz hazır değil.");
        return new(state);
    }

    internal Task<(string Code, DateTimeOffset Expires)> IssueSetupGrantAsync(CancellationToken stop) =>
        WriteAsync(async () =>
        {
            await DemandUninitializedAsync(stop);
            var grant = await _db.Set<StoreSetupGrant>().FindAsync([StoreSetupGrant.SingletonId], stop);
            if (grant is null)
                _db.Add(grant = new StoreSetupGrant());
            var code = StaffToken.Create();
            var expires = Now.AddMinutes(15);
            grant.Issue(StaffToken.Hash(code), expires);
            _db.AuditLogs.Add(new AuditLog { Action = "store-setup-code-issued", Reference = "store:1", OccurredAt = Now });
            return (code, expires);
        }, stop);

    internal Task<ManagerRecovery> CompleteSetupAsync(CompleteStoreSetup input, CancellationToken stop) =>
        WriteAsync(async () =>
        {
            await DemandUninitializedAsync(stop);
            var grant = await _db.Set<StoreSetupGrant>().FindAsync([StoreSetupGrant.SingletonId], stop);
            if (grant?.ExpiresAt is not { } expires || expires <= Now || !StaffToken.Matches(grant.CodeHash, input.Code))
                throw new StaffFailure(403, "setup_code_invalid", "Kurulum kodu geçersiz veya süresi dolmuş.");

            var details = ValidateStore(input.Store);
            var store = new StoreSettings();
            ApplyStore(store, details);
            _db.Add(store);
            grant.Consume(Now);
            return await CreateManagerAsync(input.DisplayName, input.Username, input.Password, input.PasswordConfirmation, stop);
        }, stop);

    internal async Task<StoreBrand> ShopBrandAsync(CancellationToken stop) =>
        await _db.Set<StoreSettings>().AsNoTracking().Select(x => new StoreBrand(x.Name, x.Logo)).SingleOrDefaultAsync(stop)
        ?? new(StoreSettings.DefaultName, null);

    internal async Task<StoreDetails> ShopDetailsAsync(string hash, CancellationToken stop)
    {
        (await InventoryActorAsync(hash, stop)).DemandOwner();
        var record = await _db.Set<StoreSettings>().AsNoTracking().SingleOrDefaultAsync(stop);
        return record is null ? new(StoreSettings.DefaultName, null, null, null, null, 0) : Details(record);
    }

    internal Task<StoreDetails> UpdateShopAsync(string hash, SaveStoreDetails input, CancellationToken stop) =>
        InventoryWriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            var details = ValidateStore(input);
            var store = await _db.Set<StoreSettings>().FindAsync([StoreSettings.SingletonId], stop);
            if (input.ExpectedVersion != (store?.Version ?? 0))
                throw StaffFailure.Conflict("Mağaza bilgileri değişti. Sayfayı yenileyip tekrar deneyin.");

            if (store is null)
                _db.Add(store = new StoreSettings());
            ApplyStore(store, details);
            _db.AuditLogs.Add(new AuditLog
            {
                Action = "store-settings-changed", Reference = "store:1", OccurredAt = Now, ActorUserId = actor.User.Id
            });
            return Details(store);
        }, stop);

    private async Task DemandUninitializedAsync(CancellationToken stop)
    {
        var state = (await SetupStatusAsync(stop)).State;
        if (state == StoreSetupState.Ready)
            throw new StaffFailure(409, "store_already_setup", "Mağaza kurulumu zaten tamamlandı.");
        if (state != StoreSetupState.Required)
            throw new StaffFailure(409, "store_recovery_required", "Yönetici kaydı doğrulanamadı. Sunucu yöneticisine başvurun.");
    }

    private async Task DemandRegistrationReadyAsync(CancellationToken stop)
    {
        if ((await SetupStatusAsync(stop)).State != StoreSetupState.Ready)
            throw new StaffFailure(409, "store_setup_required", "Mağaza kurulumu henüz tamamlanmadı.");
    }

    private static SaveStoreDetails ValidateStore(SaveStoreDetails? input)
    {
        if (input is null) throw StaffFailure.Invalid("Mağaza bilgileri zorunludur.");
        var name = StoreText(input.Name, 48) ?? throw StaffFailure.Invalid("Mağaza adı zorunludur.");
        var phone = StoreText(input.Phone, 32);
        var email = StoreText(input.Email, 254);
        var address = StoreText(input.Address, 400);
        if (phone is not null && (phone.Count(char.IsAsciiDigit) is < 7 or > 15 ||
            phone.Any(x => !char.IsAsciiDigit(x) && x is not ('+' or ' ' or '(' or ')' or '-' or '.')) ||
            phone.IndexOf('+', 1) >= 0))
            throw StaffFailure.Invalid("Telefon numarası geçersiz.");
        if (!IdentityInput.ValidEmail(email)) throw StaffFailure.Invalid("E-posta adresi geçersiz.");
        if (input.RemoveLogo && input.Logo is not null) throw StaffFailure.Invalid("Logo işlemini yeniden seçin.");
        return input with { Name = name, Phone = phone, Email = email, Address = address,
            Logo = input.Logo is null ? null : CatalogPng.Clean(input.Logo) };
    }

    private static string? StoreText(string? input, int max)
    {
        var value = input?.Trim();
        if (value?.Length > max || value?.Any(char.IsControl) == true)
            throw StaffFailure.Invalid("Mağaza bilgisi izin verilen biçime veya uzunluğa uymuyor.");
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static void ApplyStore(StoreSettings row, SaveStoreDetails input) =>
        row.Update(input.Name, input.Phone, input.Email, input.Address, input.Logo, input.RemoveLogo);

    private static StoreDetails Details(StoreSettings row) =>
        new(row.Name, row.Phone, row.Email, row.Address, row.Logo, row.Version);
}
