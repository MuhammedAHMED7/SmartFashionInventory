using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Windows.Forms;
using DevExpress.LookAndFeel;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.InventoryUi;
using SmartFashionInventory.Services;
using SmartFashionInventory.TransferUi;
using SmartFashionInventory.PurchaseUi;
using SmartFashionInventory.SalesUi;
using SmartFashionInventory.OperationsUi;
using DevExpress.XtraPrinting;
using Xunit;

namespace SmartFashionInventory.Tests;

[CollectionDefinition(DesktopTestCollection.Name, DisableParallelization = true)]
public sealed class DesktopTestCollection
{
    public const string Name = "Interactive WinForms";
}

[Collection(DesktopTestCollection.Name)]
public sealed partial class StaffWinFormsTests
{
    private const string OwnerConnection = "SFI_V3_UI_TEST_ADMIN_CONNECTION";
    private const string RuntimeConnection = "SFI_V3_UI_TEST_CONNECTION";

    [InteractiveWinFormsFact]
    public async Task ConnectionActionsFitAtTheMinimumWindowSize()
    {
        await RunOnDesktopAsync(async () =>
        {
            using var http = new HttpClient(new ReadyHandler()) { BaseAddress = new Uri("https://localhost:7147") };
            using var form = new ServerConnectionForm(new DesktopApiClient(http), new StaffApiClient(http));
            form.Show();
            form.Size = form.MinimumSize;
            await Task.Yield();
            AssertButtonsFit(form);
            form.Close();
        });
    }

    [InteractiveWinFormsFact]
    [Trait("Phase", "08")]
    [Trait("Area", "Desktop")]
    public async Task OperationsFormsRenderAndFilterNoticesAndReports()
    {
        var profile = new StaffProfile(1, "Örnek Personel", new StaffRole(5, "cashier", "Kasiyer"),
            [new WorkLocation(2, "Örnek Reyon", 2)], [InventoryPermissions.InventoryRead]);
        using var handler = new OperationsFormsHandler(profile);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7147") };
        var client = new StaffApiClient(http);
        await client.SignInAsync(false, new StaffLogin("fixture", "fixture"));
        await RunOnDesktopAsync(async () =>
        {
            using (var inbox = new NoticeForm(client, () => { }))
            {
                inbox.Show();
                var view = Assert.IsType<GridView>(Elements(inbox).OfType<GridControl>().Single().MainView);
                await EventuallyAsync(() => view.RowCount == 1, "notice row");
                Assert.Equal("Satış tamamlandı", view.GetRowCellValue(view.GetVisibleRowHandle(0), "Title"));
                var mode = Field<ComboBoxEdit>(inbox, "Okuma durumu");
                mode.SelectedIndex = mode.Properties.Items.IndexOf("Okunmamış Bildirimler");
                await EventuallyAsync(() => handler.Unread && view.RowCount == 0, "notice filter");
                inbox.Close();
            }
            using var report = new ReportForm(client);
            report.Show();
            var rows = Assert.IsType<GridView>(Elements(report).OfType<GridControl>().Single().MainView);
            await EventuallyAsync(() => rows.RowCount == 1, "report rows");
            Assert.Equal("Örnek Ürün", rows.GetRowCellValue(rows.GetVisibleRowHandle(0), "Name"));
            Assert.Null(rows.Columns.ColumnByFieldName("Gross"));
            Field<TextEdit>(report, "Ürün No").Text = "1";
            Button(report, "Uygula").PerformClick();
            await EventuallyAsync(() => handler.ProductFiltered, "product filter");
            using var pdf = new System.IO.MemoryStream();
            ReportForm.ExportPdf(OperationsFormsHandler.SampleReport, "Stok Durumu Raporu", pdf);
            Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf.GetBuffer(), 0, 4));
            report.Close();
        });
    }

    private sealed class OperationsFormsHandler(StaffProfile profile) : HttpMessageHandler
    {
        internal bool Unread { get; private set; }
        internal bool ProductFiltered { get; private set; }
        internal static ReportPage SampleReport => new(
            [new(1, null, null, "Örnek Ürün", "TEST", "Reyon", "Normal", 7, 2, 5, null, null, null)], 1, 1, 50, false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            var url = request.RequestUri!;
            var now = DateTimeOffset.UtcNow;
            object result;
            if (url.AbsolutePath.EndsWith("/login", StringComparison.Ordinal))
                result = new StaffSession("fixture", now.AddMinutes(10), "fixture", profile);
            else if (url.AbsolutePath.EndsWith("/notifications", StringComparison.Ordinal))
            {
                Unread = url.Query.Contains("unread=true", StringComparison.Ordinal);
                result = new PageResult<NoticeRow>(Unread ? [] :
                    [new(1, "sales-confirm", "Satış tamamlandı", "Örnek belge", NoticeLevel.Success, now, now)], Unread ? 0 : 1, 1, 25);
            }
            else if (url.AbsolutePath.EndsWith("/options", StringComparison.Ordinal))
                result = new ReportOptions([new("stock", "Stok Durumu Raporu", false)], profile.Locations, [], [], [], []);
            else
            {
                ProductFiltered = url.Query.Contains("productId=1", StringComparison.Ordinal);
                result = SampleReport;
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(result) });
        }
    }

    [InteractiveWinFormsFact]
    [Trait("Phase", "07")]
    [Trait("Area", "Desktop")]
    public async Task KeyboardBarcodeAndReceiptDocumentWorkOnRealWinForms()
    {
        var profile = new StaffProfile(1, "Örnek Satıcı", new StaffRole(4, "salesperson", "Satıcı"),
            [new WorkLocation(2, "Örnek Reyon", 2)], [SalesPermissions.Sell]);
        using var handler = new SalesKeyboardHandler(profile);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7147") };
        var client = new StaffApiClient(http);
        await client.SignInAsync(false, new StaffLogin("fixture", "fixture"));
        await RunOnDesktopAsync(async () =>
        {
            await Task.Yield();
            using (var cart = new SaleCartForm(client, profile.Locations, null))
            {
                Console.WriteLine("Sale cart constructed");
                cart.Show();
                Console.WriteLine("Sale cart shown");
                cart.Activate();
                await Task.Yield();
                var barcode = Field<TextEdit>(cart, "Barkod, SKU veya Ürün Adı");
                barcode.Focus();
                Assert.True(barcode.ContainsFocus);
                // Feed the scanner text and Enter into this editor's WinForms message path.
                // System-wide SendKeys can target another foreground process on a shared desktop.
                barcode.Text = "8691234567890";
                const int KeyDown = 0x0100;
                var enter = Message.Create(barcode.Handle, KeyDown, (IntPtr)Keys.Enter, IntPtr.Zero);
                Assert.True(barcode.PreProcessMessage(ref enter), "The scanner Enter key was not consumed.");
                await EventuallyAsync(() => handler.BarcodeRead && Button(cart, "Sepete Ekle / Güncelle").Enabled, "keyboard barcode search");
                Click(cart, "Sepete Ekle / Güncelle");
                var grid = Elements(cart).OfType<GridControl>().Single();
                Assert.Equal(1, Assert.IsType<GridView>(grid.MainView).RowCount);
                Click(cart, "Taslağı Kaydet");
                Assert.Equal(new SaleQuantity(12, 1), Assert.Single(cart.Result!.Lines));
            }

            var receipt = new SaleReceipt(1, 1, "SF-0000000001", "Örnek Mağaza", DateTimeOffset.UtcNow, "Satıcı", "Kasiyer", "Örnek Reyon",
                1225, 0, 1225, [new SoldItem(1, 12, "TEST-12", "Triko", "M", "Bordo", 1, 1225, 1225, 0)], [], false);
            using var form = new SaleReceiptForm(receipt);
            form.Show();
            await Task.Yield();
            Console.WriteLine("Sale receipt shown");
            using var printing = new PrintingSystem();
            using var link = form.CreatePrintLink(printing);
            link.CreateDocument();
            Assert.NotEmpty(printing.Pages);
            Console.WriteLine("Receipt print document generated");
            using var pdf = new System.IO.MemoryStream();
            link.ExportToPdf(pdf);
            Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(pdf.GetBuffer(), 0, 4));
            form.Close();
        });
    }

    private sealed class SalesKeyboardHandler(StaffProfile profile) : HttpMessageHandler
    {
        internal bool BarcodeRead { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            var uri = request.RequestUri!;
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            if (uri.AbsolutePath.EndsWith("/login", StringComparison.Ordinal))
                response.Content = JsonContent.Create(new StaffSession("fixture", DateTimeOffset.UtcNow.AddMinutes(10), "fixture", profile));
            else
            {
                BarcodeRead = uri.Query.Contains("q=8691234567890", StringComparison.Ordinal);
                response.Content = JsonContent.Create<SaleProduct[]>(BarcodeRead ?
                    [new SaleProduct(12, "TEST-12", "Triko", "8691234567890", "M", "Bordo", 1225, 10, false)] : []);
            }
            return Task.FromResult(response);
        }
    }

    [InteractiveWinFormsFact]
    [Trait("Phase", "06")]
    [Trait("Area", "Desktop")]
    public async Task PurchasingWorkspaceLoadsOrdersAndSupplierPages()
    {
        var profile = new StaffProfile(1, "Örnek Personel", new StaffRole(7, "purchasing-officer", "Satın Alma Görevlisi"),
            [new WorkLocation(1, "Depo", 1)], [PurchasePermissions.Manage]);
        using var handler = new PurchasingWorkspaceHandler(profile);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7147") };
        var client = new StaffApiClient(http);
        await client.SignInAsync(false, new StaffLogin("fixture", "fixture"));
        await RunOnDesktopAsync(async () =>
        {
            using var form = new PurchaseWorkspace(client, profile);
            Console.WriteLine("Purchasing UI: window constructed.");
            form.Show();
            Console.WriteLine("Purchasing UI: window shown.");
            form.Size = form.MinimumSize;
            var grid = Elements(form).OfType<GridControl>().Single();
            var view = Assert.IsType<GridView>(grid.MainView);
            await EventuallyAsync(() => grid.Enabled && view.RowCount == 1, "purchase grid row");
            Assert.Equal("SA-ORNEK", view.GetRowCellValue(view.GetVisibleRowHandle(0), "Number"));
            AssertButtonsFit(form);
            var mode = Field<ComboBoxEdit>(form, "Satın alma görünümü");
            // Start polling before a change can invoke an error dialog on the calling thread.
            var supplierPage = EventuallyAsync(() => handler.SawSuppliers && grid.Enabled && view.RowCount == 1, "supplier page");
            mode.SelectedIndex = mode.Properties.Items.IndexOf("Tedarikçiler");
            await supplierPage;
            Assert.Equal("Örnek Firma", view.GetRowCellValue(view.GetVisibleRowHandle(0), "Company"));
            Assert.NotNull(Button(form, "Tedarikçi Ekle"));
            form.Close();
        });
    }

    private sealed class PurchasingWorkspaceHandler(StaffProfile profile) : HttpMessageHandler
    {
        internal bool SawSuppliers { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            var path = request.RequestUri!.AbsolutePath;
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            var date = DateOnly.FromDateTime(DateTime.Today);
            if (path.EndsWith("/login", StringComparison.Ordinal))
                response.Content = JsonContent.Create(new StaffSession("fixture", DateTimeOffset.UtcNow.AddMinutes(10), "fixture", profile));
            else if (path.EndsWith("/suppliers", StringComparison.Ordinal))
            {
                SawSuppliers = true;
                response.Content = JsonContent.Create(new PageResult<SupplierRow>(
                    [new(1, "TED-1", "Örnek Firma", null, null, null, true)], 1, 1, 25));
            }
            else
                response.Content = JsonContent.Create(new PageResult<PurchaseOrderRow>(
                    [new(1, "SA-ORNEK", 1, "Örnek Firma", 1, "Depo", date, null, PurchaseStatus.Ordered, 1234, 1234, 2)], 1, 1, 25));
            return Task.FromResult(response);
        }
    }

    [InteractiveWinFormsFact]
    [Trait("Phase", "05")]
    [Trait("Area", "Desktop")]
    public async Task TransferWorkspaceShowsRowsAndAppliesTheTransitFilter()
    {
        var profile = new StaffProfile(1, "Örnek Personel", new StaffRole(3, "department-supervisor", "Reyon Sorumlusu"),
            [new WorkLocation(2, "Kadın Reyonu", 2)], [TransferPermissions.Request]);
        using var handler = new TransferWorkspaceHandler(profile);
        using var http = new HttpClient(handler) { BaseAddress = new Uri("https://localhost:7147") };
        var client = new StaffApiClient(http);
        await client.SignInAsync(false, new StaffLogin("fixture", "fixture"));
        await RunOnDesktopAsync(async () =>
        {
            using var form = new StockRequestsForm(client, profile);
            Console.WriteLine("Transfer workspace constructed");
            form.Show();
            Console.WriteLine("Transfer workspace displayed");
            form.Size = form.MinimumSize;
            var grid = Elements(form).OfType<GridControl>().Single();
            var view = Assert.IsType<GridView>(grid.MainView);
            await EventuallyAsync(() => grid.Enabled && view.RowCount == 1, "transfer grid row");
            Assert.Equal("ST-TEST", view.GetRowCellValue(view.GetVisibleRowHandle(0), "Number"));
            AssertButtonsFit(form);
            var mode = Field<ComboBoxEdit>(form, "Talep görünümü");
            mode.SelectedIndex = mode.Properties.Items.IndexOf("Yoldaki Ürünler");
            await EventuallyAsync(() => handler.SawTransit && grid.Enabled && view.RowCount == 0, "transit filter and empty grid");
            Assert.Contains(Elements(form), x => x.Text == "Kayıt bulunamadı.");
            form.Close();
        });
    }

    private sealed class TransferWorkspaceHandler(StaffProfile profile) : HttpMessageHandler
    {
        internal bool SawTransit { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            var uri = request.RequestUri!;
            var now = DateTimeOffset.UtcNow;
            var response = new HttpResponseMessage(HttpStatusCode.OK);
            if (uri.AbsolutePath.EndsWith("/login", StringComparison.Ordinal))
                response.Content = JsonContent.Create(new StaffSession("fixture", now.AddMinutes(10), "fixture", profile));
            else
            {
                SawTransit = uri.Query.Contains("transit=true", StringComparison.Ordinal);
                StockRequestRow[] rows = SawTransit ? [] :
                    [new(1, "ST-TEST", profile.DisplayName, 1, "Depo", 2, "Kadın Reyonu", TransferStatus.Pending, 0, now)];
                response.Content = JsonContent.Create(new PageResult<StockRequestRow>(rows, rows.Length, 1, 25));
            }
            return Task.FromResult(response);
        }
    }

    [WinFormsPostgresFact("AUTH")]
    public async Task IdentityScreensAndRoleWorkflowsUseRealWindowsControlsAndPostgres()
    {
        var ownerDatabase = TestConnection(OwnerConnection, "AUTH", out var ownerName);
        var runtimeDatabase = TestConnection(RuntimeConnection, "AUTH", out var runtimeName);
        Assert.Equal(ownerName, runtimeName);

        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, ownerDatabase);
        await using var db = new InventoryDbContext(options.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));

        // Reproduce a realistic maximum page without needing employee data or credentials.
        db.AuditLogs.AddRange(Enumerable.Range(1, 108).Select(i => new AuditLog
        {
            Action = "synthetic-acceptance-data",
            Reference = $"identity:ui-check-{i}-{new string('x', 96)}",
            OccurredAt = DateTimeOffset.UtcNow
        }));
        await db.SaveChangesAsync();

        await GrantFixturePermissionsAsync(db, runtimeDatabase);
        await GrantOperationsReadsAsync(db, runtimeDatabase);
        await using var api = await TestApi.StartAsync("Development", runtimeDatabase);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var managerName = $"UI.Owner.{suffix}";
        using var bootstrap = api.Services.CreateScope();
        var authority = bootstrap.ServiceProvider.GetRequiredService<StaffIdentity>();
        await authority.BootstrapAsync("Örnek Mağaza Yöneticisi", managerName, password, password, default);

        using var ownerHttp = api.CreateClient();
        ownerHttp.MaxResponseContentBufferSize = 16_384;
        var manager = new StaffApiClient(ownerHttp);
        var managerProfile = await manager.SignInAsync(true, new StaffLogin(managerName, password));
        var loadedHistory = await manager.GetAsync<IdentityAuditRow[]>("/staff/history");
        Assert.Equal(100, loadedHistory.Length);

        using var registrationHttp = api.CreateClient();
        var registrar = new StaffApiClient(registrationHttp);
        var choices = await registrar.RegistrationOptionsAsync();
        var department = choices.Locations.First(site => site.Kind == 2);
        var warehouse = choices.Locations.Single(site => site.Kind == 1);
        var applicants = choices.Roles.Select(role => (
            Username: $"UI.Role{role.Id}.{suffix}", Role: role, Location: role.Id == 6 ? warehouse : department)).ToArray();
        foreach (var employee in applicants)
        {
            await registrar.RegisterAsync(new RegisterEmployee($"Örnek {employee.Role.Name}", employee.Username, null,
                employee.Role.Id, employee.Location.Id, password, password));
        }

        var extraAssistant = $"UI.Assistant2.{suffix}";
        var rejected = $"UI.Reject.{suffix}";
        await registrar.RegisterAsync(new RegisterEmployee("İkinci Yönetici Yardımcısı", extraAssistant, null, 2, department.Id, password, password));
        await registrar.RegisterAsync(new RegisterEmployee("Reddedilecek Başvuru", rejected, null, 4, department.Id, password, password));
        var seller = applicants.Single(employee => employee.Role.Id == 4);
        var pending = await Assert.ThrowsAsync<StaffApiException>(() =>
            registrar.SignInAsync(false, new StaffLogin(seller.Username, password)));
        Assert.Equal(HttpStatusCode.Forbidden, pending.Status);
        Assert.Contains("onay bekliyor", pending.Message, StringComparison.OrdinalIgnoreCase);

        var requests = await manager.GetAsync<StaffRequest[]>("/staff/requests");
        foreach (var request in requests.Where(row => row.Username != seller.Username && row.Username != rejected))
        {
            await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{request.Id}/decision",
                new DecideAccount(true, request.RequestedRole.Id, [request.RequestedLocation!.Id], null));
        }

        using var assistantHttp = api.CreateClient();
        var assistant = new StaffApiClient(assistantHttp);
        var assistantAccount = applicants.Single(employee => employee.Role.Id == 2);
        var assistantProfile = await assistant.SignInAsync(false, new StaffLogin(assistantAccount.Username, password));
        using var secondHttp = api.CreateClient();
        var secondAssistant = new StaffApiClient(secondHttp);
        var secondProfile = await secondAssistant.SignInAsync(false, new StaffLogin(extraAssistant, password));
        Assert.NotEqual(assistantProfile.Id, secondProfile.Id);

        await RunOnDesktopAsync(async () =>
        {
            CheckIdentityFormElements(registrar, choices);
            Console.WriteLine("WinForms: identity form surfaces rendered");

            using var assistantDashboard = new StaffDashboard(assistant, assistantProfile);
            assistantDashboard.Show();
            await HomeReadyAsync(assistantDashboard);
            await WithManagementWindowAsync(assistantDashboard, async (window, tabs) =>
            {
                var queue = SelectPage(tabs, "Çalışan Onayları · Bekleyen Başvurular");
                Assert.DoesNotContain(Elements(queue), control => control.Text is "Onayla" or "Reddet");
                SelectRow<StaffRequest>(queue, row => row.Username == seller.Username);
                await EditAsync(queue, "Kabul Öner", "Başvuru Önerisi", dialog =>
                    Field<TextEdit>(dialog, "Gerekçe").Text = "Arayüz kabul testi");
                await EventuallyAsync(() => Rows<StaffRequest>(queue).Any(row =>
                    row.Username == seller.Username && row.Reviews.Any(review => review.RecommendApproval)), "recommendation reload");
                Assert.False(window.IsDisposed);
            });
            Click(assistantDashboard, "Çıkış Yap");
            Assert.True(assistantDashboard.IsDisposed);

            using var managerDashboard = new StaffDashboard(manager, managerProfile);
            managerDashboard.Show();
            Assert.Equal("Yönetim Paneli", managerDashboard.Text);
            await HomeReadyAsync(managerDashboard);
            await WithManagementWindowAsync(managerDashboard, async (window, tabs) =>
            {
                var queue = SelectPage(tabs, "Çalışan Onayları · Bekleyen Başvurular");
                SelectRow<StaffRequest>(queue, row => row.Username == seller.Username);
                await EditAsync(queue, "Onayla", "Başvuruyu Onayla", dialog =>
                    Field<TextEdit>(dialog, "Karar Gerekçesi").Text = "Arayüz onayı");
                SelectRow<StaffRequest>(queue, row => row.Username == seller.Username && row.Status == (int)EmployeeRequestStatus.Approved);
                Assert.Equal("Onaylandı", FocusedStatus(queue));

                SelectRow<StaffRequest>(queue, row => row.Username == rejected);
                await EditAsync(queue, "Reddet", "Başvuruyu Reddet", dialog =>
                    Field<TextEdit>(dialog, "Karar Gerekçesi").Text = "Arayüz ret testi");
                SelectRow<StaffRequest>(queue, row => row.Username == rejected && row.Status == (int)EmployeeRequestStatus.Rejected);
                Assert.Equal("Reddedildi", FocusedStatus(queue));

                var employees = SelectPage(tabs, "Çalışanlar");
                SelectRow<EmployeeRow>(employees, row => row.Username == seller.Username);
                await EditAsync(employees, "Görev ve Konumu Değiştir", "Görev ve Çalışma Konumları", dialog =>
                {
                    var roles = Field<ComboBoxEdit>(dialog, "Atanacak Görev");
                    roles.SelectedIndex = Array.FindIndex(choices.Roles, role => role.Id == 5);
                });
                await EventuallyAsync(() => Rows<EmployeeRow>(employees).Any(row =>
                    row.Username == seller.Username && row.RoleId == 5 && row.Locations.Single().Id == department.Id), "assignment reload");

                SelectRow<EmployeeRow>(employees, row => row.Username == seller.Username);
                await ConfirmAsync(window, employees, "Askıya Al");
                SelectRow<EmployeeRow>(employees, row => row.Username == seller.Username && row.Status == (int)AccountStatus.Suspended);
                Assert.Equal("Askıya Alındı", FocusedStatus(employees));
                await ConfirmAsync(window, employees, "Yeniden Etkinleştir");
                SelectRow<EmployeeRow>(employees, row => row.Username == seller.Username && row.Status == (int)AccountStatus.Active);
                Assert.Equal("Aktif", FocusedStatus(employees));

                var helpers = SelectPage(tabs, "Yönetici Yardımcıları");
                Assert.Equal(2, Rows<EmployeeRow>(helpers).Length);
                SelectRow<EmployeeRow>(helpers, row => row.Username == assistantAccount.Username);
                await EditAsync(helpers, "Yetki Ver", "Örnek Yönetici Yardımcısı · Yetki Devri", dialog =>
                {
                    Field<ComboBoxEdit>(dialog, "Yetki").SelectedIndex = 0;
                    Field<ComboBoxEdit>(dialog, "Çalışma Konumu").SelectedIndex = 0;
                });

                var delegations = SelectPage(tabs, "Rol ve Yetki Yönetimi");
                await EventuallyAsync(() => Rows<DelegationRow>(delegations).Any(row => row.UserId == assistantProfile.Id), "delegation grid");
                SelectRow<DelegationRow>(delegations, row => row.UserId == assistantProfile.Id);
                Click(delegations, "Yetkiyi Kaldır");
                await EventuallyAsync(() => tabs.Enabled && Rows<DelegationRow>(delegations).Any(row =>
                    row.UserId == assistantProfile.Id && row.RevokedAt is not null), "revocation reload");

                var locations = SelectPage(tabs, "Çalışma Konumları");
                Assert.Equal(4, Rows<WorkLocation>(locations).Length);
                Click(locations, "Yenile");
                await EventuallyAsync(() => tabs.Enabled, "location refresh");
                Assert.Equal(100, Rows<IdentityAuditRow>(SelectPage(tabs, "İşlem Geçmişi")).Length);
            });

            await CheckCatalogWorkspaceAsync(managerDashboard);
            Click(managerDashboard, "Çıkış Yap");
            Assert.True(managerDashboard.IsDisposed);
            foreach (var employee in applicants)
            {
                using var employeeHttp = api.CreateClient();
                var client = new StaffApiClient(employeeHttp);
                var profile = await client.SignInAsync(false, new StaffLogin(employee.Username, password));
                using var panel = new StaffDashboard(client, profile);
                panel.Show();
                var expected = employee.Role.Id switch
                {
                    2 => "Yönetici Yardımcısı Paneli",
                    3 => "Reyon Paneli",
                    4 or 5 => "Kasa Paneli",
                    6 => "Depo Paneli",
                    7 => "Satın Alma Paneli",
                    _ => throw new InvalidOperationException("Unexpected role fixture.")
                };
                Assert.Equal(expected, panel.Text);
                Assert.Contains(Elements(panel), control => control.Text.StartsWith($"Çalışan: {profile.DisplayName}", StringComparison.Ordinal));
                Assert.Contains(Elements(panel), control => control.Text.Contains(employee.Location.Name, StringComparison.Ordinal));
                Assert.Equal(employee.Role.Id == 2, Elements(panel).OfType<SimpleButton>().Any(control => Equals(control.Tag, "Çalışanlar")));
                AssertButtonsFit(panel);
                Click(panel, "Çıkış Yap");
                Assert.True(panel.IsDisposed);
                await client.SignOutAsync();
            }

            // Preserve real salesperson coverage after the assignment of the first user to cashier.
            await manager.SendAsync(HttpMethod.Put, $"/staff/employees/{(await manager.GetAsync<EmployeeRow[]>("/staff/employees")).Single(row => row.Username == seller.Username).Id}/assignment",
                new AssignEmployee(4, [department.Id]));
            using var sellerClientHttp = api.CreateClient();
            var sellerClient = new StaffApiClient(sellerClientHttp);
            var sellerProfile = await sellerClient.SignInAsync(false, new StaffLogin(seller.Username, password));
            using var sellerPanel = new StaffDashboard(sellerClient, sellerProfile);
            sellerPanel.Show();
            Assert.Equal("Satış Danışmanı Paneli", sellerPanel.Text);
            Click(sellerPanel, "Çıkış Yap");
            await sellerClient.SignOutAsync();

            using var desktopHttp = api.CreateClient();
            using var connection = new ServerConnectionForm(new DesktopApiClient(desktopHttp), new StaffApiClient(desktopHttp));
            connection.Show();
            await EventuallyAsync(() => Button(connection, "Yönetim Girişi").Enabled, "initial ready");
            Assert.True(Button(connection, "Kaydol").CanFocus);
            Assert.False(Button(connection, "Yeniden Dene").Visible);
            AssertButtonsFit(connection);
            var display = Screen.FromControl(connection).Bounds;
            Console.WriteLine($"WinForms layout: {display.Width}x{display.Height}, {connection.DeviceDpi} DPI, {Screen.AllScreens.Length} display(s)");
            await api.StopAsync();
            await connection.RefreshStoreAsync();
            await EventuallyAsync(() => Elements(connection).Any(control =>
                control.Text.StartsWith("Mağazaya şu anda ulaşılamıyor.", StringComparison.Ordinal)), "disconnect state");
            Assert.False(Button(connection, "Personel Girişi").Enabled);
            await api.RestartAsync();
            Click(connection, "Yeniden Dene");
            await EventuallyAsync(() => Button(connection, "Personel Girişi").Enabled, "same-window reconnection");
            Assert.True(Button(connection, "Kaydol").CanFocus);
            Assert.False(Button(connection, "Yeniden Dene").Visible);
            Click(connection, "Çıkış");
            Assert.True(connection.IsDisposed);
        });

        var denied = await Assert.ThrowsAsync<StaffApiException>(() =>
            registrar.SignInAsync(false, new StaffLogin(rejected, password)));
        Assert.Equal(HttpStatusCode.Forbidden, denied.Status);
        Assert.Contains("reddedildi", denied.Message, StringComparison.OrdinalIgnoreCase);
        await manager.SignOutAsync();
        var loggedOut = await Assert.ThrowsAsync<StaffApiException>(() => manager.GetAsync<StaffProfile>("/me"));
        Assert.Equal(HttpStatusCode.Unauthorized, loggedOut.Status);
        Assert.Equal(936, await db.Stocks.SumAsync(row => row.OnHand));
    }

    private static async Task GrantFixturePermissionsAsync(InventoryDbContext owner, string runtimeConnection)
    {
        var name = new NpgsqlConnectionStringBuilder(runtimeConnection).Username;
        Assert.Matches(@"^sfi_v3_ui_[0-9a-f]{10}$", name!);
        using var quoting = new NpgsqlCommandBuilder();
        var role = quoting.QuoteIdentifier(name!);
        await using var connection = new NpgsqlConnection(owner.Database.GetConnectionString());
        await connection.OpenAsync();
        await using var grant = new NpgsqlCommand($"""
            GRANT USAGE ON SCHEMA sfi_v3 TO {role};
            GRANT SELECT ON sfi_v3."Roles", sfi_v3."Users", sfi_v3."Permissions", sfi_v3."RolePermissions",
              sfi_v3."UserPermissions", sfi_v3."UserLocationAssignments", sfi_v3."EmployeeRequests",
              sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority", sfi_v3."InventoryLocations", sfi_v3."StaffSessions",
              sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers", sfi_v3."AuditLogs", sfi_v3."Products",
              sfi_v3."__EFMigrationsHistory" TO {role};
            GRANT SELECT, INSERT ON sfi_v3."StoreSetupGrant",sfi_v3."StoreSettings" TO {role};
            GRANT UPDATE ("CodeHash","ExpiresAt","ConsumedAt") ON sfi_v3."StoreSetupGrant" TO {role};
            GRANT UPDATE ("Name","Phone","Email","Address","Logo","Version") ON sfi_v3."StoreSettings" TO {role};
            GRANT EXECUTE ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) TO {role};
            GRANT INSERT ON sfi_v3."Users", sfi_v3."UserPermissions", sfi_v3."UserLocationAssignments",
              sfi_v3."EmployeeRequests", sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority",
              sfi_v3."StaffSessions", sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers", sfi_v3."AuditLogs" TO {role};
            GRANT UPDATE ON sfi_v3."Users", sfi_v3."UserPermissions", sfi_v3."EmployeeRequests",
              sfi_v3."EmployeeRequestReviews", sfi_v3."StoreAuthority", sfi_v3."StaffSessions",
              sfi_v3."StaffSessionRefreshes", sfi_v3."AuthorityTransfers" TO {role};
            GRANT DELETE ON sfi_v3."UserLocationAssignments" TO {role};
            GRANT SELECT ON sfi_v3."Categories", sfi_v3."CatalogValues", sfi_v3."ProductImages", sfi_v3."InventoryStocks" TO {role};
            GRANT INSERT ON sfi_v3."Products" TO {role};
            GRANT USAGE ON SEQUENCE sfi_v3."Products_Id_seq" TO {role};
            GRANT USAGE ON SEQUENCE sfi_v3."Users_Id_seq", sfi_v3."UserPermissions_Id_seq",
              sfi_v3."EmployeeRequests_Id_seq", sfi_v3."AuditLogs_Id_seq" TO {role};
            """, connection);
        await grant.ExecuteNonQueryAsync();

        await using var limited = new NpgsqlConnection(runtimeConnection);
        await limited.OpenAsync();
        await using var verify = new NpgsqlCommand("""
            SELECT NOT has_schema_privilege(current_user, 'sfi_v3', 'CREATE')
                AND NOT has_table_privilege(current_user, 'sfi_v3."Products"', 'UPDATE')
                AND NOT has_table_privilege(current_user, 'sfi_v3."AuditLogs"', 'DELETE')
                AND has_table_privilege(current_user, 'sfi_v3."StaffSessions"', 'INSERT');
            """, limited);
        Assert.True((bool)(await verify.ExecuteScalarAsync())!);
    }

    private static string TestConnection(string variable, string scenario, out string? database)
    {
        var accepted = InventoryDatabaseOptions.TryValidate(FixtureConnection(variable, scenario), true,
            out var connection, out database);
        Assert.True(accepted && database!.StartsWith("sfi_v3_test_ui_", StringComparison.Ordinal),
            "The WinForms fixture requires a dedicated local acceptance database.");
        return connection!;
    }

    private static void CheckIdentityFormElements(StaffApiClient client, RegistrationOptions choices)
    {
        using (var personnel = new StaffLoginForm(client, management: false))
        {
            personnel.Show();
            Assert.Equal("Personel Girişi", personnel.Text);
            Assert.NotNull(Button(personnel, "Kaydol"));
            Assert.True(Field<TextEdit>(personnel, "Şifre").Properties.UseSystemPasswordChar);
            AssertButtonsFit(personnel);
        }
        Console.WriteLine("WinForms: personnel sign-in rendered");

        using (var management = new StaffLoginForm(client, management: true))
        {
            management.Show();
            Assert.Equal("Yönetim Girişi", management.Text);
            Assert.DoesNotContain(Elements(management), control => control.Text == "Kaydol");
            Assert.True(Field<TextEdit>(management, "Şifre").Properties.UseSystemPasswordChar);
            AssertButtonsFit(management);
        }
        Console.WriteLine("WinForms: management sign-in rendered");

        using var registration = new StaffRegistrationForm(client, choices);
        registration.Show();
        Assert.True(Field<TextEdit>(registration, "Şifre").Properties.UseSystemPasswordChar);
        Assert.True(Field<TextEdit>(registration, "Şifre Tekrarı").Properties.UseSystemPasswordChar);
        Assert.NotNull(Field<TextEdit>(registration, "Ad Soyad"));
        Assert.NotNull(Field<TextEdit>(registration, "Kullanıcı Adı"));
        Assert.NotNull(Field<TextEdit>(registration, "İş E-postası (isteğe bağlı)"));
        Assert.Equal(6, Field<ComboBoxEdit>(registration, "Görev Seçiniz").Properties.Items.Count);
        Assert.NotNull(Field<ComboBoxEdit>(registration, "Reyon / Çalışma Konumu"));
        AssertButtonsFit(registration);
    }

    private static async Task CheckCatalogWorkspaceAsync(StaffDashboard dashboard)
    {
        async Task ExerciseAsync()
        {
            CatalogWorkspace? workspace = null;
            try
            {
                await EventuallyAsync(() => (workspace = Application.OpenForms.OfType<CatalogWorkspace>().SingleOrDefault()) is not null,
                    "open DevExpress catalog workspace");
                var tabs = Elements(workspace!).OfType<XtraTabControl>().Single();
                var products = SelectPage(tabs, "Ürünler");
                await SwitchToProductTableAsync(dashboard);
                var grid = Grid(products);
                await EventuallyAsync(() => tabs.Enabled && grid.DataSource is CatalogProduct[] rows && rows.Length > 0, "catalog rows");
                Assert.Contains(Elements(workspace!), control => control.Text == "Kritik Stok");
                Assert.Contains(Elements(workspace!), control => control.Text == "Stok Hareketleri");
                await EditAsync(workspace!, "Ürün Ekle", "Ürün Ekle", dialog =>
                {
                    Field<TextEdit>(dialog, "Ürün Adı").Text = "Açık Deneme Ürünü";
                    Field<TextEdit>(dialog, "SKU").Text = "UI-P4-001";
                    Field<TextEdit>(dialog, "Model Kodu").Text = "UI-P4-MODEL";
                    Field<TextEdit>(dialog, "Ürün Türü").Text = "Gömlek";
                    Field<TextEdit>(dialog, "Satış Fiyatı (TL)").Text = "10,21";
                    foreach (var label in new[] { "Kategori", "Marka", "Beden", "Renk" })
                        Field<ComboBoxEdit>(dialog, label).SelectedIndex = 0;
                });
                await EventuallyAsync(() => tabs.Enabled && grid.DataSource is CatalogProduct[] values &&
                    values.Any(product => product.Sku == "UI-P4-001" && product.SalePriceKurus == 1021), "saved catalog grid row");
                var models = SelectPage(tabs,"Stok Durumu");
                await EventuallyAsync(()=>tabs.Enabled && Grid(models).DataSource is StockModel[] { Length: > 0 },"model navigation");
                var levels = SelectPage(tabs, "Beden ve Konum");
                await EventuallyAsync(() => tabs.Enabled && Grid(levels).DataSource is StockRow[] balances && balances.Length > 0, "stock tab navigation");
            }
            finally { NavigateRail(dashboard, "Ana Sayfa"); }
        }

        var exercise = ExerciseAsync();
        NavigateRail(dashboard, "Ürünler");
        await exercise;
        Assert.Equal("Ana Sayfa", dashboard.ActivePage);
    }

    private static async Task WithManagementWindowAsync(StaffDashboard panel, Func<StaffManagementForm, XtraTabControl, Task> exercise)
    {
        async Task InteractAsync()
        {
            StaffManagementForm? active = null;
            try
            {
                await EventuallyAsync(() => (active = Elements(panel).OfType<StaffManagementForm>().SingleOrDefault(form => form.Visible)) is not null,
                    "open visible personnel management workspace");
                var tabs = Elements(active!).OfType<XtraTabControl>().Single();
                await EventuallyAsync(() => tabs.Enabled && Elements(tabs).OfType<GridControl>().All(grid => grid.DataSource is not null),
                    "load personnel management and bind each grid");
                await exercise(active!, tabs);
            }
            finally { NavigateRail(panel, "Ana Sayfa"); }
        }

        var interaction = InteractAsync();
        NavigateRail(panel, "Çalışanlar");
        await interaction;
        Assert.Equal("Ana Sayfa", panel.ActivePage);
    }

    private static async Task EditAsync(Control page, string command, string title, Action<StaffEditor> fill)
    {
        var action = Button(page, command);
        await EventuallyAsync(() => action is { Enabled: true, Visible: true }, "available action " + command);
        async Task InteractAsync()
        {
            StaffEditor? dialog = null;
            try
            {
                await EventuallyAsync(() => (dialog = Application.OpenForms.OfType<StaffEditor>().SingleOrDefault(form => form.Text == title)) is not null,
                    "open " + title);
                fill(dialog!);
                Click(dialog!, "Tamam");
            }
            finally
            {
                if (dialog is { Visible: true, DialogResult: DialogResult.None })
                    dialog.Close();
            }
        }

        var interaction = InteractAsync();
        Click(page, command);
        await interaction;
        await EventuallyAsync(() => page.Enabled, "finish " + command);
    }

    private static async Task ConfirmAsync(StaffManagementForm owner, Control page, string command)
    {
        async Task RespondAsync()
        {
            Form? dialog = null;
            await EventuallyAsync(() => (dialog = Application.OpenForms.Cast<Form>()
                .SingleOrDefault(form => form.Modal && form != owner && form.Text == owner.Text)) is not null,
                "open confirmation for " + command);
            dialog!.DialogResult = DialogResult.Yes;
        }

        var confirmation = RespondAsync();
        Click(page, command);
        await confirmation;
        await EventuallyAsync(() => page.Enabled, "finish " + command);
    }

    private static XtraTabPage SelectPage(XtraTabControl tabs, string title)
    {
        var page = tabs.TabPages.Cast<XtraTabPage>().Single(item => item.Text == title);
        tabs.SelectedTabPage = page;
        Assert.Same(page, tabs.SelectedTabPage);
        return page;
    }

    private static GridControl Grid(Control page) => Elements(page).OfType<GridControl>().Single();
    private static T[] Rows<T>(Control page) => Assert.IsType<T[]>(Grid(page).DataSource);

    private static string FocusedStatus(Control page)
    {
        var view = Assert.IsType<GridView>(Grid(page).MainView);
        return view.GetRowCellDisplayText(view.FocusedRowHandle, "Status");
    }

    private static void SelectRow<T>(Control page, Predicate<T> match)
    {
        var view = Assert.IsType<GridView>(Grid(page).MainView);
        var index = Array.FindIndex(Rows<T>(page), match);
        Assert.InRange(index, 0, Rows<T>(page).Length - 1);
        view.FocusedRowHandle = view.GetRowHandle(index);
        Assert.True(view.GetFocusedRow() is T row && match(row), "The DevExpress grid did not focus the expected row.");
    }

    private static void AssertButtonsFit(Form form)
    {
        var workArea = form.RectangleToScreen(form.ClientRectangle);
        foreach (var button in Elements(form).OfType<SimpleButton>().Where(control => control.Visible))
        {
            var bounds = button.RectangleToScreen(button.ClientRectangle);
            Assert.True(workArea.Contains(bounds), $"{form.Text}: {button.Text} {bounds} is outside {workArea}.");
        }
    }

    private static T Field<T>(Control parent, string name) where T : Control =>
        Elements(parent).OfType<T>().Single(control => control.AccessibleName == name);

    private static SimpleButton Button(Control parent, string title) =>
        Elements(parent).OfType<SimpleButton>().Single(button => button.Text == title);

    private static void Click(Control form, string title)
    {
        var button = Button(form, title);
        Assert.True(button.Enabled && button.Visible, $"The control '{title}' was not usable.");
        button.PerformClick();
    }

    private static IEnumerable<Control> Elements(Control control) =>
        control.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Elements(child)));

    private static async Task EventuallyAsync(Func<bool> condition, string check)
    {
        var till = DateTime.UtcNow.AddSeconds(7);
        while (!condition() && DateTime.UtcNow < till)
        {
            if (Application.OpenForms.Cast<Form>().FirstOrDefault(form => form.Modal && form.Text == "SmartFashionInventory") is { } error)
            {
                error.DialogResult = DialogResult.OK;
                throw new InvalidOperationException($"An unexpected UI error was shown while checking {check}.");
            }

            await Task.Delay(30);
        }
        Assert.True(condition(), check);
    }

    private static readonly Lazy<Task<Control>> DesktopDispatcher = new(StartDesktopDispatcher);

    private static Task<Control> StartDesktopDispatcher()
    {
        var ready = new TaskCompletionSource<Control>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("tr-TR");
                Application.EnableVisualStyles();
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException, threadScope: true);
                using var dispatcher = new Control();
                _ = dispatcher.Handle;
                dispatcher.BeginInvoke(() => ready.SetResult(dispatcher));
                Application.Run(new ApplicationContext());
            }
            catch (Exception error) { ready.TrySetException(error); }
        }) { IsBackground = true, Name = "SmartFashionInventory WinForms tests" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return ready.Task;
    }

    private static async Task RunOnDesktopAsync(Func<Task> test, TimeSpan? timeout = null,
        [System.Runtime.CompilerServices.CallerMemberName] string scenario = "")
    {
        var dispatcher = await DesktopDispatcher.Value.WaitAsync(TimeSpan.FromSeconds(10));
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.BeginInvoke(async () =>
        {
            Exception? failure = null;
            try
            {
                SmartFashionInventory.Presentation.CrimsonTheme.Apply(false);
                await test();
            }
            catch (Exception error) { failure = error; }
            finally
            {
                try
                {
                    foreach (var open in Application.OpenForms.Cast<Form>().Reverse().ToArray())
                        if (open.IsHandleCreated && !open.InvokeRequired) open.Close();
                }
                catch (Exception cleanup) { failure ??= cleanup; }
                if (failure is null) finished.SetResult(); else finished.SetException(failure);
            }
        });
        try { await finished.Task.WaitAsync(timeout ?? TimeSpan.FromSeconds(90)); }
        catch (TimeoutException) when (!finished.Task.IsCompleted)
        {
            throw new TimeoutException($"The WinForms dispatcher did not finish {scenario}.");
        }
    }

    private sealed class ReadyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new ServiceHealth(ServiceHealth.Healthy))
            });
    }

    private class InteractiveWinFormsFactAttribute : FactAttribute
    {
        public InteractiveWinFormsFactAttribute()
        {
            if (!OperatingSystem.IsWindows() || !Environment.UserInteractive)
                Skip = "An interactive Windows session is required.";
        }
    }

    private static string? FixtureConnection(string variable, string scenario) =>
        Environment.GetEnvironmentVariable(variable + "_" + scenario) ?? Environment.GetEnvironmentVariable(variable);

    private sealed class WinFormsPostgresFactAttribute : InteractiveWinFormsFactAttribute
    {
        public WinFormsPostgresFactAttribute(string scenario)
        {
            if (string.IsNullOrWhiteSpace(FixtureConnection(OwnerConnection, scenario)) ||
                string.IsNullOrWhiteSpace(FixtureConnection(RuntimeConnection, scenario)))
                Skip = "Interactive Windows and the isolated PostgreSQL runtime fixture are required.";
        }
    }
}
