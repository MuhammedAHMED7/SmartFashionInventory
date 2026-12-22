using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Forms;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.OperationsUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    [InteractiveWinFormsFact]
    [Trait("Phase", "09")]
    [Trait("Area", "Desktop")]
    [Trait("Case", "V3-T23")]
    public async Task CrimsonAppearancePreservesPreferencesContrastAndDesignerConstructors()
    {
        var directory = Path.Combine(Path.GetTempPath(), "sfi-crimson-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            var logo = Path.Combine(directory, "sample.png");
            File.WriteAllBytes(logo, SwatchPng("CN", CrimsonTheme.Crimson));
            await RunOnDesktopAsync(async () =>
            {
                var settings = new DesktopAppearance(directory);
                using var overrideSettings = DesktopAppearance.UseForTest(settings);
                settings.SetBrand("Örnek Mağaza", logo, false);
                settings.SetDark(true);
                var reopened = new DesktopAppearance(directory);
                reopened.Load();
                Assert.Equal(new DesktopPreferences("Örnek Mağaza", true), reopened.Preferences);
                using var imported = reopened.OpenLogo();
                Assert.NotNull(imported);
                Assert.InRange(imported.Width, 1, 512);
                var json = File.ReadAllText(Path.Combine(directory, "appearance.json"));
                using var data = JsonDocument.Parse(json);
                Assert.Equal(new[] { "Compact", "Dark", "LargeText", "StoreName", "Toasts" },
                    data.RootElement.EnumerateObject().Select(entry => entry.Name).Order(StringComparer.Ordinal).ToArray());

                foreach (var dark in new[] { false, true })
                {
                    CrimsonTheme.Apply(dark);
                    var palette = CrimsonTheme.Palette;
                    foreach (var (text, background) in new[]
                    {
                        (palette.Text, palette.Canvas), (palette.Text, palette.Card), (palette.Muted, palette.Card),
                        (palette.Text, palette.Selected), (Color.White, CrimsonTheme.Crimson),
                        (CrimsonTheme.SidebarText, palette.Sidebar), (CrimsonTheme.SidebarMuted, palette.Sidebar),
                        (palette.SuccessInk, palette.Card), (palette.WarningInk, palette.Card),
                        (palette.InfoInk, palette.Card), (palette.DangerInk, palette.Card)
                    })
                        Assert.True(Contrast(text, background) >= 4.5, $"{text} over {background}");
                }

                Func<Form>[] factories = [() => new StaffLoginForm(), () => new StaffRegistrationForm(), () => new StaffDashboard(),
                    () => new ServerConnectionForm(), () => new CatalogWorkspace(), () => new StaffManagementForm(),
                    () => new ReportForm(), () => new NoticeForm(), () => new SalesWorkspace(),
                    () => new PurchaseUi.PurchaseWorkspace(), () => new TransferUi.StockRequestsForm()];
                foreach (var create in factories)
                {
                    using var form = create();
                    form.Show();
                    Assert.True(form.IsHandleCreated);
                    form.Close();
                }
                await Task.CompletedTask;
            });
        }
        finally
        {
            foreach (var name in new[] { "sample.png", "store-logo.png", "appearance.json" }) File.Delete(Path.Combine(directory, name));
            if (Directory.Exists(directory)) Directory.Delete(directory);
        }
    }

    [InteractiveWinFormsFact]
    [Trait("Phase", "11")]
    [Trait("Area", "Desktop")]
    [Trait("Case", "V3-T24")]
    public async Task LongDocumentReferenceCanBeReadAndSelectedFromTheActualControls()
    {
        const string number = "SIPARIS-2026-0000000000000000000000003128";
        await RunOnDesktopAsync(() =>
        {
            using var window = new CrimsonForm { ClientSize = new Size(550, 270) };
            window.Controls.Add(DesktopLayout.DocumentReference(number));
            var view = Assert.Single(Elements(window).OfType<TextEdit>());
            var summary = Assert.Single(Elements(window).OfType<LabelControl>());
            window.Show();
            Assert.Equal(number, summary.AccessibleName);
            Assert.Contains("…", summary.Text);
            Assert.False(view.Visible);
            Click(window, "Tam numarayı göster");
            Assert.True(view.Visible && view.Properties.ReadOnly);
            Assert.Equal(number, view.SelectedText);
            Click(window, "Tam numarayı gizle");
            Assert.False(view.Visible);
            return Task.CompletedTask;
        });
    }

    [WinFormsPostgresFact("CRIMSON")]
    [Trait("Phase", "09")]
    [Trait("Area", "Desktop")]
    [Trait("Case", "V3-T24")]
    public async Task CrimsonDesktopRendersSevenScopedWorkspacesAndOperationalViewsOnWindows()
    {
        var ownerDatabase = TestConnection(OwnerConnection, "CRIMSON", out var ownerName);
        var runtimeDatabase = TestConnection(RuntimeConnection, "CRIMSON", out var runtimeName);
        Assert.Equal(ownerName, runtimeName);

        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, ownerDatabase);
        await using var db = new InventoryDbContext(options.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));
        await GrantFixturePermissionsAsync(db, runtimeDatabase);
        await GrantOperationsReadsAsync(db, runtimeDatabase);
        var displayProducts = await db.Products.OrderBy(x => x.NameKey).ThenBy(x => x.Id).Take(6).ToArrayAsync();
        for (var index = 0; index < displayProducts.Length; index++)
        {
            var sampleImage = new ProductImage { ProductId = displayProducts[index].Id };
            sampleImage.Replace(ProductSamplePng(index));
            db.Add(sampleImage);
        }
        await db.SaveChangesAsync();

        await using var api = await TestApi.StartAsync("Development", runtimeDatabase, settings: ["--Gemini:ApiKey="]);
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(25));
        var run = Guid.NewGuid().ToString("N")[..9];
        var managerName = $"Crimson.Owner.{run}";
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync(
                "Deneme Mağaza Yöneticisi", managerName, password, password, default);

        using var managerHttp = api.CreateClient();
        var manager = new StaffApiClient(managerHttp);
        var owner = await manager.SignInAsync(true, new StaffLogin(managerName, password));
        var choices = await manager.RegistrationOptionsAsync();
        var department = choices.Locations.First(x => x.Kind == 2);
        var warehouse = choices.Locations.First(x => x.Kind == 1);
        var sellerItem = await db.Stocks.Where(x => x.LocationId == department.Id && x.OnHand > x.Reserved)
            .Select(x => new { x.ProductId, x.Product.Sku }).FirstAsync();
        if (displayProducts.All(product => product.Id != sellerItem.ProductId))
        {
            var sellerPhoto = new ProductImage { ProductId = sellerItem.ProductId };
            sellerPhoto.Replace(ProductSamplePng());
            db.Add(sellerPhoto);
            await db.SaveChangesAsync();
        }
        var applicants = choices.Roles.Select(role => (
            Username: $"Crimson.Role{role.Id}.{run}", Role: role, Location: role.Id is 6 or 7 ? warehouse : department)).ToArray();
        using var publicHttp = api.CreateClient();
        var registrar = new StaffApiClient(publicHttp);
        foreach (var account in applicants)
            await registrar.RegisterAsync(new RegisterEmployee("Deneme " + account.Role.Name, account.Username, null,
                account.Role.Id, account.Location.Id, password, password));
        Console.WriteLine("Crimson: seven accounts registered; approving the fixture requests");
        foreach (var request in await manager.GetAsync<StaffRequest[]>("/staff/requests"))
            await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{request.Id}/decision",
                new DecideAccount(true, request.RequestedRole.Id, [request.RequestedLocation!.Id], "Deneme ortamı"));

        Console.WriteLine("Crimson: opening real WinForms in STA");
        var evidence = Environment.GetEnvironmentVariable("SFI_V3_CRIMSON_EVIDENCE");
        var premiumEvidence = Environment.GetEnvironmentVariable("SFI_V4_CREAM_EVIDENCE");
        if (premiumEvidence is not null)
        {
            var buyerName = applicants.Single(a => a.Role.Id == 7).Username;
            var buyer = await db.Set<User>().SingleAsync(u => u.Username == buyerName);
            var now = DateTimeOffset.UtcNow;
            var supplier = new Supplier { Code = "DEMO-TED", Company = "Örnek Tekstil",
                CompanyKey = "ORNEK TEKSTIL", Contact = "Deneme Temsilcisi", CreatedAt = now, UpdatedAt = now };
            db.Add(supplier);
            await db.SaveChangesAsync();
            var order = new PurchaseOrder { Number = "DEMO-PO-15", CreatedBy = buyer.Id, CreatedAt = now };
            var today = DateOnly.FromDateTime(now.LocalDateTime);
            order.SetDraft(supplier.Id, warehouse.Id, today, today.AddDays(5), null);
            var line = new PurchaseOrderLine { ProductId = sellerItem.ProductId };
            line.SetDraft(12, 14900);
            order.Lines.Add(line);
            order.Record(PurchaseEventKind.Create, buyer.Id, now);
            db.Add(order);
            await db.SaveChangesAsync();
        }
        async Task CaptureAsync(string slug, Form form)
        {
            await EvidenceAsync(evidence, slug, form);
            if (premiumEvidence is null) return;
            var previous = CrimsonTheme.IsDark;
            try
            {
                foreach (var dark in new[] { false, true })
                {
                    CrimsonTheme.Apply(dark);
                    await EvidenceAsync(Path.Combine(premiumEvidence, dark ? "dark" : "light"), slug, form);
                }
            }
            finally { CrimsonTheme.Apply(previous); }
        }
        var local = Path.Combine(Path.GetTempPath(), "sfi-theme-" + run);
        await RunOnDesktopAsync(async () =>
        {
            using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(local));
            using var connection = new ServerConnectionForm(new DesktopApiClient(publicHttp), registrar);
            var startup = System.Diagnostics.Stopwatch.GetTimestamp();
            connection.Show();
            Console.WriteLine("Crimson: server connection form shown");
            await EventuallyAsync(() => Button(connection, "Personel Girişi").Enabled, "HTTPS entry");
            Phase11VerificationTests.Measure("WinForms connection window ready", 36, 1,
                [System.Diagnostics.Stopwatch.GetElapsedTime(startup).TotalMilliseconds]);
            connection.Size = connection.MinimumSize;
            await Task.Delay(80);
            AssertButtonsFit(connection);
            await CaptureAsync("server-connection", connection);
            connection.Hide();
            if (premiumEvidence is not null)
            {
                using var setup = new StoreSetupForm(registrar);
                setup.Show();
                Assert.True(Field<TextEdit>(setup, "Kurulum Kodu").Properties.UseSystemPasswordChar);
                await CaptureAsync("first-run", setup);
            }

            using (var entry = new StaffLoginForm(registrar, false))
            {
                entry.Show();
                var hidden = Field<TextEdit>(entry, "Şifre");
                var toggle = Field<CheckEdit>(entry, "Şifreyi göster");
                Assert.True(hidden.Properties.UseSystemPasswordChar);
                toggle.Checked = true;
                await Task.Yield();
                Assert.False(hidden.Properties.UseSystemPasswordChar);
                toggle.Checked = false;
                await Task.Yield();
                Assert.True(hidden.Properties.UseSystemPasswordChar);
                Click(entry, "Giriş Yap");
                Assert.Contains(Elements(entry), c => c.Text == "Kullanıcı adınızı ve şifrenizi girin.");
                entry.Close();
            }
            using (var entry = new StaffLoginForm(registrar, false))
            {
                entry.Show();
                Assert.True(Field<TextEdit>(entry, "Kullanıcı Adı").ContainsFocus);
                await CaptureAsync("personnel-login", entry);
                entry.Close();
            }
            using (var management = new StaffLoginForm(registrar, true))
            {
                management.Show();
                Assert.DoesNotContain(Elements(management), c => c.Text == "Kaydol");
                await CaptureAsync("management-login", management);
                management.Close();
            }
            using (var registration = new StaffRegistrationForm(registrar, choices))
            {
                registration.Show();
                var role = Field<ComboBoxEdit>(registration, "Görev Seçiniz");
                Assert.Equal(6, role.Properties.Items.Count);
                Assert.DoesNotContain(role.Properties.Items.Cast<string>(), x => x == "Mağaza Yöneticisi");
                role.SelectedIndex = 2;
                Assert.NotEmpty(Field<ComboBoxEdit>(registration, "Reyon / Çalışma Konumu").Properties.Items);
                await CaptureAsync("registration", registration);
                registration.Close();
            }

            using (var shell = new StaffDashboard(manager, owner, new DesktopApiClient(managerHttp)))
            {
                shell.Show();
                await HomeReadyAsync(shell);
                Assert.Contains(Elements(shell), c => c.Text == "Net Satış");
                var chartType = Field<ComboBoxEdit>(shell, "Gösterge grafiği");
                var siteChart = chartType.Properties.Items.IndexOf("Konuma Göre Stok");
                Assert.True(siteChart >= 0);
                chartType.SelectedIndex = siteChart;
                bool SitesShown() => Elements(shell).Any(control => control.Visible && control.AccessibleName == "Konumlara göre grafik" &&
                    Elements(control).OfType<LabelControl>().Count(label => label.Visible && choices.Locations.Any(site => site.Name == label.Text)) >= 2);
                await EventuallyAsync(SitesShown, "stock location names shown");
                await CaptureAsync("manager-light-expanded", shell);
                var original = shell.ActivePage;
                shell.Size = new Size(1366, 768);
                await Task.Yield();
                Assert.True(KeyButton(shell, "Çıkış Yap").Visible);
                shell.WindowState = FormWindowState.Maximized;
                await Task.Yield();
                Assert.Equal(original, shell.ActivePage);
                shell.WindowState = FormWindowState.Minimized;
                await Task.Yield();
                shell.WindowState = FormWindowState.Normal;
                await Task.Yield();
                Assert.Equal(original, shell.ActivePage);
                KeyButton(shell, "Menüyü daralt").PerformClick();
                Assert.True(shell.SidebarCollapsed);
                Assert.Equal(original, shell.ActivePage);
                var signOut = KeyButton(shell, "Çıkış Yap");
                Assert.True(signOut.Visible && signOut.Enabled && signOut.Height >= CrimsonTheme.ActionHeight);
                Assert.NotNull(signOut.ImageOptions.SvgImage);
                KeyButton(shell, "Koyu temaya geç").PerformClick();
                Assert.True(CrimsonTheme.IsDark);
                Assert.Equal(original, shell.ActivePage);
                await EventuallyAsync(SitesShown, "stock location names shown in dark mode");
                await CaptureAsync("manager-dark-collapsed", shell);
                KeyButton(shell, "Menüyü genişlet").PerformClick();
                KeyButton(shell, "Açık temaya geç").PerformClick();
                Assert.False(CrimsonTheme.IsDark);

                NavigateRail(shell, "Ürünler");
                var catalog = await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
                await SwitchToProductTableAsync(shell);
                await EventuallyAsync(() => Elements(catalog).OfType<GridControl>().Any(g => g.Visible && g.DataSource is CatalogProduct[] { Length: > 0 }), "catalog data");
                var productActions = Button(catalog, "Ürün Ekle").Parent!;
                Assert.Same(Button(catalog, "Ürün Ekle"), productActions.Controls[0]);
                Field<SimpleButton>(catalog, "Ürün görünümünü değiştir").PerformClick();
                var cards = Field<ProductCards>(catalog, "Ürün Kartları");
                await EventuallyAsync(() => cards.Visible && Elements(cards).OfType<PictureEdit>().Any(p => p.Visible && p.Image is not null), "visible thumbnail");
                await EventuallyAsync(() => Elements(cards).OfType<PictureEdit>().Count(p => p.Visible && p.Image is not null) >= 3,
                    "varied synthetic product thumbnails");
                await CaptureAsync("products-cards", shell);
                Field<SimpleButton>(catalog, "Ürün görünümünü değiştir").PerformClick();
                await EventuallyAsync(() => !cards.Visible, "grid toggle");
                NavigateRail(shell, "Stok Yönetimi");
                var stock = await VisibleWorkspaceAsync<CatalogWorkspace>(shell);
                await EventuallyAsync(() => Elements(stock).OfType<GridControl>().Any(g => g.Visible && g.DataSource is StockModel[] { Length: > 0 }), "stock models");
                Click(stock,"Beden ve konumları aç");
                await EventuallyAsync(() => Elements(stock).OfType<GridControl>().Any(g => g.Visible && g.DataSource is StockRow[] { Length: > 0 }), "stock data");
                await CaptureAsync("stock", shell);
                NavigateRail(shell, "Raporlar");
                var reports = await VisibleWorkspaceAsync<ReportForm>(shell);
                await EventuallyAsync(() => Elements(reports).OfType<GridControl>().Any(g => g.DataSource is not null), "report rows");
                var reportType = Field<ComboBoxEdit>(reports, "Rapor");
                var chartIndex = reportType.Properties.Items.IndexOf("Konuma Göre Stok");
                Assert.True(chartIndex > 0);
                reportType.SelectedIndex = chartIndex;
                await EventuallyAsync(() => Button(reports, "Grafiği Aç").Enabled && Button(reports, "Uygula").Enabled, "authorized chart action");
                Click(reports, "Grafiği Aç");
                await EventuallyAsync(() => Elements(reports).OfType<ChartControl>().Any(c => c.Visible && c.Series.Count > 0), "report chart");
                await CaptureAsync("reports-chart", shell);
                NavigateRail(shell, "Bildirimler");
                var notices = await VisibleWorkspaceAsync<NoticeForm>(shell);
                await EventuallyAsync(() => Grid(notices).DataSource is not null, "notice rows");
                Assert.True(Assert.IsType<GridView>(Grid(notices).MainView).RowCount > 0);
                await CaptureAsync("notification-center", shell);
                KeyButton(shell, "Önceki sayfa (Alt+Sol)").PerformClick();
                Assert.Equal("Raporlar", shell.ActivePage);
                if (premiumEvidence is not null)
                {
                    NavigateRail(shell, "Çalışanlar");
                    var staff = await VisibleWorkspaceAsync<StaffManagementForm>(shell);
                    await EventuallyAsync(() => Elements(staff).OfType<DevExpress.XtraTab.XtraTabControl>().Single().Enabled &&
                        Elements(staff).OfType<GridControl>().Any(g => g.Visible && g.DataSource is not null), "staff workspace ready");
                    await CaptureAsync("staff-management", shell);
                    NavigateRail(shell, "Mağaza Ayarları");
                    var settings = await VisibleWorkspaceAsync<StoreSettingsForm>(shell);
                    await EventuallyAsync(() => Button(settings, "Kaydet").Enabled, "store settings");
                    await CaptureAsync("store-settings", shell);
                }
                shell.Close();
            }

            var slugs = new[] { "assistant", "department", "seller", "cashier", "warehouse", "buyer" };
            foreach (var account in applicants)
            {
                using var http = api.CreateClient();
                var client = new StaffApiClient(http);
                var profile = await client.SignInAsync(false, new StaffLogin(account.Username, password));
                using var shell = new StaffDashboard(client, profile, new DesktopApiClient(http));
                shell.Show();
                await HomeReadyAsync(shell);
                Assert.DoesNotContain(Elements(shell), c => c.Text is "Net Satış" or "Brüt Satış");
                Assert.Equal(account.Role.Id == 2, Elements(shell).OfType<SimpleButton>().Any(b => Equals(b.Tag, "Çalışanlar")));
                await CaptureAsync(slugs[account.Role.Id - 2], shell);
                if (account.Role.Id == 4)
                {
                    Assert.DoesNotContain(Elements(shell).OfType<SimpleButton>(), b => Equals(b.Tag, "Kasa"));
                    var seller = await VisibleSellerAsync(shell);
                    await EventuallyAsync(() => Grid(seller).DataSource is not null, "seller sales");
                    await CaptureAsync("sales", shell);
                    if (premiumEvidence is not null)
                    {
                        using var guide = new SizeGuideForm(client, profile.Locations, null);
                        guide.Show();
                        await EventuallyAsync(() => Field<ComboBoxEdit>(guide, "Kategori").Properties.Items.Count > 0,
                            "size guide catalog options ready");
                        await CaptureAsync("size-guide", guide);
                    }
                    var sku = sellerItem.Sku;
                    using var cart = new SaleCartForm(client, profile.Locations, null);
                    cart.Show();
                    Field<TextEdit>(cart, "Barkod, SKU veya Ürün Adı").Text = sku;
                    Click(cart, "Ürün Ara");
                    await EventuallyAsync(() => Field<ComboBoxEdit>(cart, "Ürün / Beden / Renk").SelectedIndex >= 0 &&
                        Button(cart, "Sepete Ekle / Güncelle").Enabled, "product choice");
                    Click(cart, "Sepete Ekle / Güncelle");
                    Assert.Equal(1, Assert.IsType<GridView>(Grid(cart).MainView).RowCount);
                    await EventuallyAsync(() => Elements(cart).OfType<PictureBox>().Any(p => p.Visible && p.Image is not null), "seller thumbnail");
                    Field<TextEdit>(cart, "Barkod, SKU veya Ürün Adı").SelectionLength = 0;
                    await CaptureAsync("seller-cart", cart);
                    Click(cart, "Taslağı Kaydet");
                    var draft = await client.CommandAsync<SaleResult>(HttpMethod.Post, "/sales/requests", cart.Result!, Guid.NewGuid());
                    var sent = await client.CommandAsync<SaleResult>(HttpMethod.Post, $"/sales/requests/{draft.RequestId}/send",
                        new SaleCommand(draft.Version), Guid.NewGuid());
                    Assert.Equal(SaleStatus.Queued, sent.Status);
                    cart.Close();
                }
                else if (account.Role.Id == 5)
                {
                    NavigateRail(shell, "Kasa");
                    var cashier = await VisibleWorkspaceAsync<SalesWorkspace>(shell);
                    await EventuallyAsync(() => Grid(cashier).MainView is GridView { RowCount: > 0 } &&
                        Elements(cashier).Any(c => c.Text.Contains("×", StringComparison.Ordinal) && c.Text.Contains("·", StringComparison.Ordinal)), "cash queue and line preview");
                    await CaptureAsync("cashier-queue", shell);
                    if (premiumEvidence is not null)
                    {
                        shell.Size = new Size(880, 620);
                        var summary = Field<Panel>(cashier, "Seçili satış özeti");
                        await EventuallyAsync(() => shell.SidebarCollapsed && summary.Top >= Grid(cashier).Bottom,
                            "compact rail and stacked cashier summary on narrow work area");
                        var total = Elements(summary).OfType<LabelControl>().Single(label => label.Text.EndsWith(" ₺", StringComparison.Ordinal)
                            && !label.Text.Contains('\n'));
                        Assert.True(summary.RectangleToScreen(summary.ClientRectangle).Contains(total.RectangleToScreen(total.ClientRectangle)));
                        AssertButtonsFit(shell);
                        await CaptureAsync("cashier-compact", shell);
                    }
                }
                else if (premiumEvidence is not null && account.Role.Id == 6)
                {
                    NavigateRail(shell, "Stok Talepleri");
                    var requests = await VisibleWorkspaceAsync<TransferUi.StockRequestsForm>(shell);
                    await EventuallyAsync(() => Grid(requests).DataSource is not null, "warehouse transfer queue");
                    await CaptureAsync("warehouse-requests", shell);
                }
                else if (premiumEvidence is not null && account.Role.Id == 7)
                {
                    NavigateRail(shell, "Satın Alma");
                    var purchases = await VisibleWorkspaceAsync<PurchaseUi.PurchaseWorkspace>(shell);
                    await EventuallyAsync(() => Grid(purchases).MainView is GridView { RowCount: 1 }, "purchase list");
                    await CaptureAsync("purchasing", shell);
                    NavigateRail(shell, "Tedarikçiler");
                    var suppliers = await VisibleWorkspaceAsync<PurchaseUi.PurchaseWorkspace>(shell);
                    await EventuallyAsync(() => Grid(suppliers).MainView is GridView { RowCount: 1 }, "supplier list");
                    await CaptureAsync("suppliers", shell);
                }
                await client.SignOutAsync();
                shell.Close();
            }
            var display = Screen.PrimaryScreen!.Bounds;
            Console.WriteLine($"Crimson: real display {display.Width}x{display.Height}; {connection.DeviceDpi} DPI; {Screen.AllScreens.Length} display(s)");
        }, TimeSpan.FromMinutes(3));
        Assert.Equal(936, await db.Stocks.SumAsync(x => x.OnHand));
        File.Delete(Path.Combine(local, "appearance.json"));
        if (Directory.Exists(local)) Directory.Delete(local);
    }

    private static SimpleButton KeyButton(Control panel, string accessibleName) => Field<SimpleButton>(panel, accessibleName);

    private static void NavigateRail(StaffDashboard panel, string title)
    {
        var button = Elements(panel).OfType<SimpleButton>().Single(item => Equals(item.Tag, title));
        Assert.True(button.Visible && button.Enabled);
        button.PerformClick();
    }

    private static async Task<T> VisibleWorkspaceAsync<T>(StaffDashboard panel) where T : Control
    {
        T? workspace = null;
        await EventuallyAsync(() => (workspace = Elements(panel).OfType<T>().SingleOrDefault(c => c.Visible)) is not null, typeof(T).Name);
        return workspace!;
    }

    private static async Task<SalesWorkspace> VisibleSellerAsync(StaffDashboard panel)
    {
        NavigateRail(panel, "Satışlar");
        return await VisibleWorkspaceAsync<SalesWorkspace>(panel);
    }

    private static async Task HomeReadyAsync(StaffDashboard panel)
    {
        await EventuallyAsync(() => panel.ActivePage == "Ana Sayfa" && Elements(panel).Any(x => x.Text == "Göstergeler güncel.") &&
            Elements(panel).All(x => x.Text != "Grafik yükleniyor…"), "dashboard real data");
    }

    private static async Task EvidenceAsync(string? directory, string name, Form form)
    {
        if (directory is null) return;
        Directory.CreateDirectory(directory);
        form.Activate();
        await Task.Delay(120);
        Assert.True(form.Visible && form.IsHandleCreated, "Evidence requires a displayed WinForms window.");
        using var screenshot = new Bitmap(form.Width, form.Height, PixelFormat.Format24bppRgb);
        form.DrawToBitmap(screenshot, new Rectangle(Point.Empty, screenshot.Size));
        screenshot.Save(Path.Combine(directory, name + ".png"), ImageFormat.Png);
    }

    private static async Task GrantOperationsReadsAsync(InventoryDbContext db, string runtime)
    {
        var name = new NpgsqlConnectionStringBuilder(runtime).Username;
        Assert.Matches(@"^sfi_v3_ui_[0-9a-f]{10}$", name!);
        using var builder = new NpgsqlCommandBuilder();
        var role = builder.QuoteIdentifier(name!);
        await using var connection = new NpgsqlConnection(db.Database.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"""
            GRANT SELECT ON ALL TABLES IN SCHEMA sfi_v3 TO {role};
            GRANT INSERT ON sfi_v3."Notifications", sfi_v3."NotificationRecipients",
                sfi_v3."SaleOrders", sfi_v3."SaleOrderLines", sfi_v3."SalesEvents" TO {role};
            GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."SaleOrders" TO {role};
            GRANT UPDATE ("Result") ON sfi_v3."SalesEvents" TO {role};
            GRANT UPDATE ("NextAttemptAt","Attempts","ErrorCode","MaterializedAt","CompletedAt") ON sfi_v3."NoticeOutbox" TO {role};
            GRANT UPDATE ("ReadAt") ON sfi_v3."NotificationRecipients" TO {role};
            GRANT USAGE ON SEQUENCE sfi_v3."Notifications_Id_seq", sfi_v3."SaleOrders_Id_seq",
                sfi_v3."SaleOrderLines_Id_seq", sfi_v3."SalesEvents_Id_seq" TO {role};
            """, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static byte[] SwatchPng(string text, Color background)
    {
        using var bitmap = new Bitmap(180, 118);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(background);
        using var font = new Font("Segoe UI", 26, FontStyle.Bold);
        graphics.DrawString(text, font, Brushes.White, new PointF(57, 31));
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static byte[] ProductSamplePng(int variant = 0)
    {
        using var bitmap = new Bitmap(240, 176);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.Clear(variant % 2 == 0 ? Color.FromArgb(234, 225, 216) : Color.FromArgb(219, 229, 227));
        using var garment = new SolidBrush((variant % 4) switch
        {
            1 => Color.FromArgb(54, 84, 98), 2 => Color.FromArgb(83, 111, 95),
            3 => Color.FromArgb(119, 95, 143), _ => CrimsonTheme.Maroon
        });
        Point[] silhouette = [new(77, 24), new(99, 14), new(109, 22), new(131, 22), new(141, 14), new(163, 24),
            new(190, 70), new(161, 86), new(154, 75), new(154, 152), new(86, 152), new(86, 75), new(79, 86), new(50, 70)];
        graphics.FillPolygon(garment, silhouette);
        using var trim = new Pen(CrimsonTheme.Champagne, 2);
        graphics.DrawArc(trim, 101, 16, 38, 24, 2, 176);
        if (variant % 2 == 0) graphics.DrawLine(trim, 120, 40, 120, 152);
        else
        {
            graphics.DrawLine(trim, 95, 71, 145, 71);
            graphics.DrawLine(trim, 95, 78, 145, 78);
        }
        graphics.DrawLine(trim, 89, 144, 151, 144);
        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private static double Contrast(Color a, Color b)
    {
        static double Luminance(Color color)
        {
            static double Linear(byte channel)
            {
                var srgb = channel / 255d;
                return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
            }
            return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
        }
        var first = Luminance(a);
        var second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }
}
