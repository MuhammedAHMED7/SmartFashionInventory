using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [WinFormsPostgresFact("SETUP_RACE")]
    [Trait("Phase", "13")]
    [Trait("Case", "V4-T13-01")]
    public async Task SetupGrantRotationExpiryAtomicityAndRacesUseRealPostgresAndHttps()
    {
        var (db, runtime) = await SetupFixtureAsync("SETUP_RACE");
        await using var storage = db;
        var clock = new SetupClock();
        await using var host = await TestApi.StartAsync("Development", runtime, clock, settings: ["--Gemini:ApiKey="]);
        using var http = host.CreateClient();
        using var second = host.CreateClient();
        var client = new StaffApiClient(http);
        Assert.Equal(StoreSetupState.Required, (await client.StoreStatusAsync(default)).State);
        var rejected = await Assert.ThrowsAsync<StaffApiException>(() => client.RegisterAsync(
            new("Deneme Başvurusu", "BlockedStaff", null, 4, 1, "not-used", "not-used")));
        Assert.Equal("store_setup_required", rejected.Code);
        Assert.Equal(HttpStatusCode.Conflict, rejected.Status);

        var initial = await IssueGrantAsync(host);
        var current = await IssueGrantAsync(host);
        Assert.False(string.Equals(initial, current, StringComparison.Ordinal));
        var setup = new CompleteStoreSetup(initial, "Deneme Yönetici", "Fixture.Owner", NewFixturePassword(), "", new("Deneme Mağazası", null, null, null));
        setup = setup with { PasswordConfirmation = setup.Password };
        Assert.Equal(HttpStatusCode.Forbidden, await PostSetupAsync(http, setup));
        clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(HttpStatusCode.Forbidden, await PostSetupAsync(http, setup with { Code = current }));
        current = await IssueGrantAsync(host);
        Assert.Equal(HttpStatusCode.Forbidden, await PostSetupAsync(http, setup with { Code = new string('X', 43) }));
        Assert.Equal(HttpStatusCode.BadRequest, await PostSetupAsync(http, setup with { Code = current, Store = setup.Store with { Logo = [1, 2, 3] } }));
        Assert.False(await db.Set<User>().AnyAsync());
        Assert.Empty(await db.Set<StoreSettings>().ToArrayAsync());
        Assert.Null((await db.Set<StoreSetupGrant>().AsNoTracking().SingleAsync()).ConsumedAt);

        var outcomes = await Task.WhenAll(PostSetupAsync(http, setup with { Code = current }),
            PostSetupAsync(second, setup with { Code = current, Username = "Fixture.OtherOwner" }));
        Assert.Single(outcomes, status => status == HttpStatusCode.OK);
        Assert.Single(outcomes, status => status == HttpStatusCode.Conflict);
        Assert.Equal(HttpStatusCode.Conflict, await PostSetupAsync(second, setup with { Code = current }));
        Assert.Equal(1, await db.Set<User>().CountAsync(x => x.RoleId == StoreRoles.PrimaryManager));
        Assert.Equal(1, await db.Set<StoreAuthority>().CountAsync());
        Assert.Equal(1, await db.Set<StoreSettings>().CountAsync());
        var grant = await db.Set<StoreSetupGrant>().AsNoTracking().SingleAsync();
        Assert.Null(grant.CodeHash);
        Assert.NotNull(grant.ConsumedAt);
        await host.StopAsync();
        await using var restarted = await TestApi.StartAsync("Development", runtime, clock, settings: ["--Gemini:ApiKey="]);
        using var after = restarted.CreateClient();
        Assert.Equal(StoreSetupState.Ready, (await new StaffApiClient(after).StoreStatusAsync(default)).State);
        await using var unavailable = await TestApi.StartAsync("Production");
        using var noDb = unavailable.CreateClient();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await noDb.GetAsync("/api/v1/store/status")).StatusCode);
    }

    [WinFormsPostgresFact("SETUP_UI")]
    [Trait("Phase", "13")]
    [Trait("Case", "V4-T13-02")]
    public async Task SetupRegistrationNoticesAndCentralStoreUseRealWinForms()
    {
        var (db, runtime) = await SetupFixtureAsync("SETUP_UI");
        await using var storage = db;
        var evidence = Environment.GetEnvironmentVariable("SFI_PHASE13_EVIDENCE");
        var password = NewFixturePassword();
        var site = await db.Set<InventoryLocation>().Where(x => x.Kind == LocationKind.Department).OrderBy(x => x.Id).FirstAsync();
        var legacy = new User { DisplayName = "Önceki Örnek Başvuru", Username = "Legacy.Example", NormalizedUsername = "LEGACY.EXAMPLE" };
        legacy.SetPasswordHash(new Microsoft.AspNetCore.Identity.PasswordHasher<User>().HashPassword(legacy, password), false);
        db.Add(legacy);
        await db.SaveChangesAsync();
        db.Add(new EmployeeRequest { ApplicantUserId = legacy.Id, RequestedRoleId = 4, RequestedLocationId = site.Id,
            RequestedAt = DateTimeOffset.UtcNow });
        db.Add(new AuditLog { Action = "account-requested", Reference = $"identity:{legacy.Id}", LocationId = site.Id, OccurredAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        await using var host = await TestApi.StartAsync("Development", runtime, settings: ["--Gemini:ApiKey="]);
        using var publicHttp = host.CreateClient();
        using var managerHttp = host.CreateClient();
        var client = new StaffApiClient(publicHttp);
        var manager = new StaffApiClient(managerHttp);
        await using var unreadyHost = await TestApi.StartAsync("Production");
        using var unreadyHttp = unreadyHost.CreateClient();
        await WaitStoreAsync(async () => await db.Set<Notice>().AnyAsync(n => n.OwnerId == legacy.Id));
        Assert.False(await db.Set<NoticeRecipient>().AnyAsync());
        var setupCode = await IssueGrantAsync(host);
        var scratch = Path.Combine(Path.GetTempPath(), $"sfi-setup-ui-{Guid.NewGuid():N}");

        await RunOnDesktopAsync(async () =>
        {
            using var local = DesktopAppearance.UseForTest(new DesktopAppearance(scratch));
            using var unready = new ServerConnectionForm(new DesktopApiClient(unreadyHttp), new StaffApiClient(unreadyHttp));
            unready.Show();
            await EventuallyAsync(() => Elements(unready).Any(c => c.Text == "Mağaza sistemi henüz hazır değil."),
                "unavailable database is not setup");
            Assert.False(Button(unready, "İlk Kurulum").Visible);
            unready.Hide();
            using var connection = new ServerConnectionForm(new DesktopApiClient(publicHttp), client);
            connection.Show();
            await EventuallyAsync(() => Button(connection, "İlk Kurulum") is { Enabled: true, Visible: true }, "setup button");
            Assert.False(Button(connection, "Personel Girişi").Enabled);
            Console.WriteLine("V4-T13: startup verified, constructing wizard.");
            connection.Hide();

            using var wizard = new StoreSetupForm(client);
            Console.WriteLine("V4-T13: wizard constructed.");
            wizard.Show();
            Console.WriteLine("V4-T13: wizard shown.");
            await EvidenceAsync(evidence, "01-ilk-kurulum", wizard);
            CrimsonTheme.Apply(true);
            await EvidenceAsync(evidence, "10-ilk-kurulum-koyu", wizard);
            CrimsonTheme.Apply(false);
            var code = Field<TextEdit>(wizard, "Kurulum Kodu");
            Assert.True(code.Properties.UseSystemPasswordChar);
            code.Text = setupCode;
            Click(wizard, "İleri");
            Field<TextEdit>(wizard, "Mağaza Adı").Text = "Örnek Moda Mağazası";
            Field<TextEdit>(wizard, "Telefon").Text = "+90 212 555 01 00";
            Field<TextEdit>(wizard, "E-posta").Text = "magaza@example.invalid";
            Field<TextEdit>(wizard, "Adres").Text = "Örnek Mahalle";
            await EvidenceAsync(evidence, "02-magaza-bilgileri", wizard);

            Click(wizard, "İleri");
            Field<TextEdit>(wizard, "Ad Soyad").Text = "Örnek Yönetici";
            Field<TextEdit>(wizard, "Kullanıcı Adı").Text = "Local.Owner";
            var pin = Field<TextEdit>(wizard, "Şifre");
            Assert.True(pin.Properties.UseSystemPasswordChar);
            var show = Field<CheckEdit>(wizard, "Şifreyi göster");
            show.Checked = true;
            await Task.Yield();
            Assert.False(pin.Properties.UseSystemPasswordChar);
            show.Checked = false;
            await Task.Yield();
            Assert.True(pin.Properties.UseSystemPasswordChar);
            await EvidenceAsync(evidence, "03-yonetici-hesabi", wizard);
            pin.Text = password;
            Field<TextEdit>(wizard, "Şifre Tekrar").Text = password;
            Click(wizard, "İleri");
            Click(wizard, "Kurulumu Tamamla");
            await EventuallyAsync(() => Elements(wizard).Any(c => c.Visible && c.Text == "Mağaza kurulumu başarıyla tamamlandı."), "success step");
            Assert.True(Field<TextEdit>(wizard, "Kurtarma Kodu").Properties.UseSystemPasswordChar);
            await EvidenceAsync(evidence, "04-kurulum-tamamlandi", wizard);
            Click(wizard, "Yönetim Girişi");
            wizard.Hide();

            connection.Show();
            Click(connection, "Bağlantıyı Kontrol Et");
            await EventuallyAsync(() => Button(connection, "Yönetim Girişi").Enabled, "management entry enabled");
            Assert.False(Button(connection, "İlk Kurulum").Visible);
            connection.Hide();
            var profile = await manager.SignInAsync(true, new("Local.Owner", password));
            using var settings = new StoreSettingsForm(manager);
            settings.Show();
            await EventuallyAsync(() => Button(settings, "Kaydet").Enabled, "settings loaded");
            Assert.Equal("Örnek Moda Mağazası", Field<TextEdit>(settings, "Mağaza Adı").Text);
            await EvidenceAsync(evidence, "05-magaza-ayarlari", settings);
            Field<TextEdit>(settings, "Mağaza Adı").Text = "Örnek Moda Atölyesi";
            Click(settings, "Kaydet");
            await EventuallyAsync(() => Elements(settings).Any(c => c.Text == "Mağaza ayarları kaydedildi."), "store settings UI save");
            settings.Hide();

            var options = await client.RegistrationOptionsAsync();
            Assert.Equal(6, options.Roles.Length);
            using var registry = new StaffRegistrationForm(client, options);
            registry.Show();
            Field<TextEdit>(registry, "Ad Soyad").Text = "Örnek Satıcı";
            Field<TextEdit>(registry, "Kullanıcı Adı").Text = "Local.Seller";
            Field<ComboBoxEdit>(registry, "Görev Seçiniz").SelectedIndex = Array.FindIndex(options.Roles, r => r.Id == 4);
            var location = Field<ComboBoxEdit>(registry, "Reyon / Çalışma Konumu");
            location.SelectedIndex = location.Properties.Items.IndexOf(site.Name);
            await EvidenceAsync(evidence, "06-kaydol", registry);
            Field<TextEdit>(registry, "Şifre").Text = Field<TextEdit>(registry, "Şifre Tekrarı").Text = password;
            _ = registry.BeginInvoke(() => Click(registry, "Kaydol"));
            await ClosePhase13DialogAsync("SmartFashionInventory");
            registry.Hide();

            var employee = await Assert.ThrowsAsync<StaffApiException>(() => client.SignInAsync(false, new("Local.Seller", password)));
            Assert.Equal("account_inactive", employee.Code);
            var pending = await manager.GetAsync<StaffRequest[]>("/staff/requests");
            Assert.Contains(pending, row => row.ApplicantId == legacy.Id && row.Status == 0);
            var sellerRequest = Assert.Single(pending, row => row.Username == "Local.Seller" && row.Status == 0);

            using var approvals = new StaffManagementForm(manager, profile, sellerRequest.Id);
            approvals.Show();
            var list = Elements(approvals).OfType<GridControl>().Single(grid => grid.Visible);
            var tabs = Elements(approvals).OfType<DevExpress.XtraTab.XtraTabControl>().Single();
            await EventuallyAsync(() => tabs.Enabled && list.DataSource is StaffRequest[] { Length: 1 } &&
                list.MainView is DevExpress.XtraGrid.Views.Grid.GridView { RowCount: 1 }, "linked pending request");
            ((DevExpress.XtraGrid.Views.Grid.GridView)list.MainView).FocusedRowHandle = 0;
            await EvidenceAsync(evidence, "07-onay-bekleyen-basvuru", approvals);
            approvals.Hide();

            await WaitStoreAsync(async () => (await manager.GetAsync<NoticeCount>("/notifications/count")).Unread >= 2);
            using var notices = new NoticeForm(manager, () => { });
            notices.Show();
            var noticeView = (DevExpress.XtraGrid.Views.Grid.GridView)Grid(notices).MainView;
            await EventuallyAsync(() => noticeView.RowCount >= 2, "durable notification");
            noticeView.FocusedRowHandle = 0;
            await EvidenceAsync(evidence, "08-yonetici-bildirimi", notices);
            _ = notices.BeginInvoke(() => Click(notices, "Bildirim Detayları"));
            await ClosePhase13DialogAsync("Bildirim Detayları", dialog => { Click(dialog, "Tamam"); return Task.CompletedTask; });
            await ClosePhase13DialogAsync("Çalışan Yönetimi", async dialog =>
            {
                await EventuallyAsync(() => Elements(dialog).OfType<GridControl>().Any(g =>
                    g.Visible && g.DataSource is StaffRequest[] { Length: 1 } linked && linked[0].Id == sellerRequest.Id),
                    "notification opens exact authorized request");
                dialog.Close();
            });
            notices.Hide();

            approvals.Show();
            _ = approvals.BeginInvoke(() => Click(approvals, "Onayla"));
            await ClosePhase13DialogAsync("Başvuruyu Onayla", async dialog =>
            {
                await EvidenceAsync(evidence, "09-basvuru-onayla", dialog);
                Click(dialog, "Tamam");
            });
            await WaitStoreAsync(async () => (await manager.GetAsync<StaffRequest>($"/staff/requests/{sellerRequest.Id}")).Status == 1);
            approvals.Hide();
            var activated = await client.SignInAsync(false, new("Local.Seller", password));
            Assert.Equal(4, activated.Role.Id);
        }, TimeSpan.FromMinutes(3));

        var duplicate = await Assert.ThrowsAsync<StaffApiException>(() => client.RegisterAsync(
            new("Örnek Satıcı", "Local.Seller", null, 4, site.Id, password, password)));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.Status);
        var unauthorized = await Assert.ThrowsAsync<StaffApiException>(() => client.CommandAsync<StoreDetails>(HttpMethod.Put,
            "/store/settings", new SaveStoreDetails("Yetkisiz", null, null, null)));
        Assert.Equal(HttpStatusCode.Forbidden, unauthorized.Status);
        Assert.Equal(2, await db.Set<Notice>().CountAsync(x => x.Kind == "account-requested"));
        Assert.Equal(2, await db.Set<NoticeRecipient>().CountAsync(x => x.Notice.Kind == "account-requested"));
        var previous = await manager.GetAsync<StoreDetails>("/store/settings");

        await using var hub = new HubConnectionBuilder().WithUrl(new Uri(host.HttpsAddress, "/hubs/notifications"), HttpTransportType.LongPolling, opts =>
        {
            opts.AccessTokenProvider = manager.NotificationTokenAsync;
            opts.HttpMessageHandlerFactory = original => { original.Dispose(); return host.CreateHandler(); };
        }).Build();
        var arrival = new System.Collections.Concurrent.ConcurrentQueue<int>();
        hub.On<int>("NoticeChanged", arrival.Enqueue);
        await hub.StartAsync();
        await client.RegisterAsync(new("Örnek Ret", "Local.Rejected", null, 4, site.Id, password, password));
        var rejected = Assert.Single(await manager.GetAsync<StaffRequest[]>("/staff/requests"), x => x.Username == "Local.Rejected");
        await WaitStoreAsync(async () =>
        {
            while (arrival.TryDequeue(out var notice))
            {
                var linked = await manager.GetAsync<NoticeDocument>($"/notifications/{notice}/target");
                if (linked.Path == $"/staff/requests/{rejected.Id}") return true;
            }
            return false;
        });
        await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{rejected.Id}/decision", new DecideAccount(false, null, null, "Örnek ret kararı"));
        var denied = await Assert.ThrowsAsync<StaffApiException>(() => client.SignInAsync(false, new("Local.Rejected", password)));
        Assert.Equal(HttpStatusCode.Forbidden, denied.Status);

        using var cashierHttp = host.CreateClient();
        var cashier = new StaffApiClient(cashierHttp);
        await cashier.RegisterAsync(new("Örnek Kasiyer", "Local.Cashier", null, 5, site.Id, password, password));
        var cashierRequest = Assert.Single(await manager.GetAsync<StaffRequest[]>("/staff/requests"), x => x.Username == "Local.Cashier");
        await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{cashierRequest.Id}/decision", new DecideAccount(true, 5, [site.Id], null));
        await cashier.SignInAsync(false, new("Local.Cashier", password));
        var product = await db.Stocks.Where(x => x.LocationId == site.Id && x.OnHand >= 2).OrderBy(x => x.ProductId)
            .Select(x => x.ProductId).FirstAsync();
        async Task<int> SellAsync()
        {
            var draft = await client.CommandAsync<SaleResult>(HttpMethod.Post, "/sales/requests", new SaveSaleRequest(null, site.Id, [new(product, 1)]), Guid.NewGuid());
            var route = $"/sales/requests/{draft.RequestId}";
            var queued = await client.CommandAsync<SaleResult>(HttpMethod.Post, route + "/send", new SaleCommand(draft.Version), Guid.NewGuid());
            var sale = await cashier.CommandAsync<SaleResult>(HttpMethod.Post, route + "/confirm", new SaleCommand(queued.Version), Guid.NewGuid());
            return sale.SaleId!.Value;
        }
        var before = await SellAsync();
        byte[] logo = [];
        await RunOnDesktopAsync(() => { logo = SwatchPng("M", Color.DarkRed); return Task.CompletedTask; });
        var updated = await manager.CommandAsync<StoreDetails>(HttpMethod.Put, "/store/settings",
            new SaveStoreDetails("Yenilenen Örnek Mağaza", previous.Phone, previous.Email, previous.Address, logo,
                ExpectedVersion: previous.Version));
        var brand = await client.StoreBrandAsync(default);
        Assert.Equal(updated.Name, brand.Name);
        Assert.NotNull(brand.Logo);
        var report = await manager.GetAsync<ReportPage>("/reports/stock/export?format=pdf");
        Assert.Equal(updated.Name, report.Brand?.Name);
        var after = await SellAsync();
        Assert.Equal(previous.Name, (await cashier.GetAsync<SaleReceipt>($"/sales/{before}/receipt")).StoreName);
        Assert.Equal(updated.Name, (await cashier.GetAsync<SaleReceipt>($"/sales/{after}/receipt")).StoreName);
        Assert.True(await db.AuditLogs.AnyAsync(x => x.Action == "store-settings-changed"));
    }

    private static async Task<(InventoryDbContext Database, string Runtime)> SetupFixtureAsync(string suffix)
    {
        var owner = TestConnection(OwnerConnection, suffix, out var ownerName);
        var runtime = TestConnection(RuntimeConnection, suffix, out var runtimeName);
        Assert.Equal(ownerName, runtimeName);
        var cfg = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(cfg, owner);
        var db = new InventoryDbContext(cfg.Options);
        try
        {
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
            await db.Database.MigrateAsync();
            Assert.True(await DevelopmentDatabase.SeedAsync(db));
            await GrantFixturePermissionsAsync(db, runtime);
            await GrantOperationsReadsAsync(db, runtime);
            using var identifier = new Npgsql.NpgsqlCommandBuilder();
            var role = identifier.QuoteIdentifier(new Npgsql.NpgsqlConnectionStringBuilder(runtime).Username!);
            var sql = $"""
                GRANT INSERT ON sfi_v3."RegisterSales",sfi_v3."RegisterSaleLines",sfi_v3."SaleSlips" TO {role};
                GRANT INSERT ("ProductId","LocationId","Reference","Kind","Before","After","Delta","ActorUserId","OccurredAt","Reason","Document","OriginalMovementId") ON sfi_v3."StockMovements" TO {role};
                GRANT UPDATE ("OnHand") ON sfi_v3."InventoryStocks" TO {role};
                GRANT UPDATE ("Quantity","QuotedKurus","QuotedOnHand","QuotedReserved") ON sfi_v3."SaleOrderLines" TO {role};
                GRANT USAGE ON SEQUENCE sfi_v3."StockMovements_Id_seq",sfi_v3."RegisterSales_Id_seq",sfi_v3."RegisterSaleLines_Id_seq" TO {role};
                """;
            await db.Database.ExecuteSqlRawAsync(sql);
            return (db, runtime);
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private static async Task<string> IssueGrantAsync(TestApi host)
    {
        using var scope = host.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<StaffIdentity>().IssueSetupGrantAsync(default)).Code;
    }

    private static async Task<HttpStatusCode> PostSetupAsync(HttpClient client, CompleteStoreSetup setup)
    {
        using var reply = await client.PostAsJsonAsync("/api/v1/store/setup", setup);
        return reply.StatusCode;
    }

    private static string NewFixturePassword() => "S!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(18));

    private static async Task WaitStoreAsync(Func<Task<bool>> check)
    {
        using var expiry = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        while (!await check())
            await Task.Delay(125, expiry.Token);
    }

    private static async Task ClosePhase13DialogAsync(string title, Func<Form, Task>? action = null)
    {
        Form? dialog = null;
        using var expiry = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while ((dialog = Application.OpenForms.Cast<Form>().SingleOrDefault(w => w.Modal && w.Text == title)) is null)
            await Task.Delay(30, expiry.Token);
        if (action is null) dialog.DialogResult = DialogResult.OK;
        else await action(dialog);
    }

    private sealed class SetupClock : TimeProvider
    {
        private TimeSpan _offset;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + _offset;
        internal void Advance(TimeSpan difference) => _offset += difference;
    }
}
