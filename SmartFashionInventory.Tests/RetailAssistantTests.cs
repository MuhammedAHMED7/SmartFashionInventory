using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Assistant;
using SmartFashionInventory.Api.Identity;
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
    [Theory]
    [Trait("Phase", "16")]
    [Trait("Area", "Assistant")]
    [InlineData("Bu ay en çok hangi ürünler satıldı?", "best")]
    [InlineData("Depomuzdaki stokları analiz et.", "stock")]
    [InlineData("En az satılan ürünler hangileri?", "slow")]
    [InlineData("Hangi ürünleri yeniden sipariş etmeliyiz?", "replenish")]
    [InlineData("Müşteriye uygun beden öner.", "guide")]
    [InlineData("Doğrudan veritabanı çalıştır", null)]
    public void RetailQuestionsRouteToBoundedTopics(string query, string? expected) =>
        Assert.Equal(expected, RetailTopics.Match(query)?.Code);

    [WinFormsPostgresFact("RETAIL")]
    [Trait("Phase", "16")]
    [Trait("Area", "Assistant")]
    [Trait("Case", "V4-T16-01")]
    public async Task RetailAssistantScopesAllSevenRolesAndUsesLocalEvidenceWhenTheProviderFails()
    {
        var (database, runtime) = await SetupFixtureAsync("RETAIL");
        await using var db = database;
        using var identifier = new Npgsql.NpgsqlCommandBuilder();
        var roleName = identifier.QuoteIdentifier(new Npgsql.NpgsqlConnectionStringBuilder(runtime).Username!);
        var purchasePermissions = $"""
            GRANT INSERT ON sfi_v3."Suppliers",sfi_v3."PurchaseOrders",sfi_v3."PurchaseOrderLines",sfi_v3."PurchaseReceipts",
                sfi_v3."PurchaseReceiptLines",sfi_v3."PurchaseEvents",sfi_v3."InventoryStocks" TO {roleName};
            GRANT UPDATE ("Status","ApprovedBy","UpdatedAt") ON sfi_v3."PurchaseOrders" TO {roleName};
            GRANT UPDATE ("Approved","Received") ON sfi_v3."PurchaseOrderLines" TO {roleName};
            GRANT UPDATE ("Result") ON sfi_v3."PurchaseEvents" TO {roleName};
            GRANT USAGE ON SEQUENCE sfi_v3."Suppliers_Id_seq",sfi_v3."PurchaseOrders_Id_seq",sfi_v3."PurchaseOrderLines_Id_seq",
                sfi_v3."PurchaseReceipts_Id_seq",sfi_v3."PurchaseReceiptLines_Id_seq",sfi_v3."PurchaseEvents_Id_seq" TO {roleName};
            """;
        await db.Database.ExecuteSqlRawAsync(purchasePermissions);
        var firstDepartment = await db.Set<InventoryLocation>().Where(x => x.Kind == LocationKind.Department)
            .OrderBy(x => x.Name).Select(x => x.Id).FirstAsync();
        var product = await db.Stocks.Where(x => x.LocationId == firstDepartment && x.OnHand - x.Reserved > 1 && x.Product.ProductType == "Gömlek")
            .OrderBy(x => x.ProductId).Select(x => x.Product).FirstAsync();
        var provider = new RetailProviderFixture();
        await using var server = await TestApi.StartAsync("Development", runtime,
            settings: ["--Notifications:WorkerEnabled=false"], configure: builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Gemini:ApiKey"] = Guid.NewGuid().ToString("N"), ["Gemini:EnableRetailProvider"] = "true",
                    ["Gemini:TimeoutSeconds"] = "1", ["Gemini:RequestsPerUserPerMinute"] = "20",
                    [$"Gemini:SizeCharts:{product.Sku}:Chest:Min"] = "90",
                    [$"Gemini:SizeCharts:{product.Sku}:Chest:Max"] = "110"
                });
                builder.Services.AddHttpClient(GeminiClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => provider);
            });
        var pwd = NewFixturePassword();
        using (var bootstrap = server.Services.CreateScope())
            await bootstrap.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync(
                "Deneme Mağaza Yöneticisi", "Retail.Owner", pwd, pwd, default);

        using var managerHttp = server.CreateClient();
        var manager = new StaffApiClient(managerHttp);
        var owner = await manager.SignInAsync(true, new("Retail.Owner", pwd));
        var options = await manager.RegistrationOptionsAsync();
        var shop = options.Locations.First(x => x.Kind == 2);
        var other = options.Locations.Last(x => x.Kind == 2);
        var warehouse = options.Locations.First(x => x.Kind == 1);
        var accounts = new List<(HttpClient Http, StaffApiClient Client, StaffProfile Profile)>();
        try
        {
            foreach (var role in options.Roles.OrderBy(x => x.Id))
                accounts.Add(await AddAsync(role.Id, role.Name, role.Id is 6 or 7 ? warehouse.Id : shop.Id));
            accounts.Add(await AddAsync(4, "İkinci Reyon Satıcısı", other.Id, "OtherSeller"));
            accounts.Add(await AddAsync(5, "İkinci Reyon Kasiyeri", other.Id, "OtherCashier"));
            var assistant = accounts[0];
            var supervisor = accounts[1].Client;
            var seller = accounts[2].Client;
            var cashier = accounts[3].Client;
            var depot = accounts[4].Client;
            var buyer = accounts[5].Client;

            var sold = await SellAsync(seller, cashier, shop.Id, 1);
            var soldOther = await SellAsync(accounts[6].Client, accounts[7].Client, other.Id, 3);
            Assert.NotEqual(sold.ReceiptNumber, soldOther.ReceiptNumber);
            var expected = await db.Set<RegisterSale>().SumAsync(x => x.GrossKurus);
            Assert.True(expected > 0);

            using var anonymous = server.CreateClient();
            using var unauthorized = await anonymous.GetAsync("/api/v1/assistant/retail/options");
            Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

            var retailOptions = await manager.RetailOptionsAsync(default);
            Assert.Contains(retailOptions.Topics, x => x.Code == "profit");
            var question = new RetailQuestion("Gelir özeti · SYNTHETIC_PRIVATE_INPUT", "profit", null, null, null, true);
            var first = await manager.RetailReportAsync(question, false, default);
            Assert.Equal("gemini", first.Mode);
            Assert.Contains(first.Metrics, m => m.Label == "Brüt satış" && m.Value == expected);
            Assert.Contains(first.Metrics, m => m.Label == "Adet" && m.Value == 4);
            Assert.Contains("Kâr hesaplanamıyor", first.Summary);
            Assert.Equal(1, provider.Calls);
            Assert.DoesNotContain("SYNTHETIC_PRIVATE_INPUT", provider.LastPayload);
            Assert.DoesNotContain(product.Sku, provider.LastPayload);
            Assert.DoesNotContain("tools", provider.LastPayload, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("responseJsonSchema", provider.LastPayload);
            Assert.Equal("cached", (await manager.RetailReportAsync(question, false, default)).Mode);
            Assert.Equal(1, provider.Calls);

            provider.Reply = """{"advice":[99],"sales":999999}""";
            var fallback = await manager.RetailReportAsync(question with { Topic = "sales" }, false, default);
            Assert.Equal("offline", fallback.Mode);
            Assert.NotNull(fallback.Notice);
            Assert.Contains(fallback.Metrics, m => m.Label == "Brüt satış" && m.Value == expected);
            provider.Offline = true;
            var offline = await manager.RetailReportAsync(question with { Topic = "performance" }, false, default);
            Assert.Equal("offline", offline.Mode);
            Assert.NotNull(offline.Notice);
            Assert.Contains(offline.Metrics, m => m.Label == "Adet" && m.Value == 4);
            provider.Offline = false;
            provider.Delay = true;
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,
                TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime);
            var timeout = await manager.RetailReportAsync(question with { Topic = "performance", From = today }, false, default);
            Assert.Equal("offline", timeout.Mode);
            Assert.NotNull(timeout.Notice);
            using (var cancel = new CancellationTokenSource())
            {
                var priorCalls = provider.Calls;
                var pending = manager.RetailReportAsync(question with { Topic = "performance", From = today.AddDays(-1) }, false, cancel.Token);
                await EventuallyAsync(() => provider.Calls > priorCalls, "provider cancellation requested");
                await cancel.CancelAsync();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
            }
            provider.Delay = false;

            await DeniedAsync(assistant.Client, "sales");
            await manager.SendAsync(HttpMethod.Post, "/staff/delegations",
                new GrantDelegation(assistant.Profile.Id, SalesPermissions.Review, shop.Id, DateTimeOffset.UtcNow.AddHours(1)));
            var reviewed = await assistant.Client.RetailReportAsync(new(null, "sales", null, null, null), false, default);
            Assert.Contains(reviewed.Metrics, m => m.Label == "Adet" && m.Value == 1);
            Assert.DoesNotContain(reviewed.Metrics, m => m.Money);
            await DeniedAsync(assistant.Client, "sales", other.Id);
            var delegation = Assert.Single(await manager.GetAsync<DelegationRow[]>("/staff/delegations"));
            await manager.SendAsync(HttpMethod.Post, $"/staff/delegations/{delegation.Id}/revocation", new { });
            await DeniedAsync(assistant.Client, "sales");

            var mix = await supervisor.RetailReportAsync(new(null, "mix", shop.Id, null, null), false, default);
            Assert.Equal(1, Assert.Single(mix.Table!.Rows).Quantity);
            Assert.False(mix.Table.Financial);
            Assert.Null(mix.Table.Rows[0].Reference);
            await DeniedAsync(supervisor, "receipts");
            await DeniedAsync(supervisor, "mix", other.Id);
            var low = await supervisor.RetailReportAsync(new(null, "replenish", null, null, null), false, default);
            Assert.NotEmpty(low.Table!.Rows);
            Assert.All(low.Table.Rows, r => Assert.Equal(shop.Name, r.Location));

            var receipt = await cashier.RetailReportAsync(new(null, "receipts", null, null, null), false, default);
            Assert.Equal(sold.ReceiptNumber, Assert.Single(receipt.Table!.Rows).Reference);
            Assert.False(receipt.Table.Financial);
            await DeniedAsync(cashier, "profit");
            var refunds = await cashier.RetailReportAsync(new(null, "returns", null, null, null), false, default);
            Assert.Contains(refunds.Metrics, x => x.Label == "Onaylı iade belgesi" && x.Value == 0);
            var stock = await depot.RetailReportAsync(new(null, "stock", null, null, null), false, default);
            Assert.All(stock.Table!.Rows, r => Assert.Equal(warehouse.Name, r.Location));
            Assert.Contains(stock.Metrics, m => m.Label == "Mevcut" && m.Value > 0);
            var supplier = await buyer.RetailReportAsync(new(null, "supplier", warehouse.Id, null, null), false, default);
            Assert.Empty(supplier.Table!.Rows);
            var vendor = await buyer.PostAsync<SupplierDetail>("/suppliers",
                new SaveSupplier(null, "DEMO-TED-16", "Deneme Tekstil", null, null, null, null, null, null, null, true));
            await ReceiveAsync(1, 10_000, "DEMO-MAL-16-A");
            await ReceiveAsync(3, 20_000, "DEMO-MAL-16-B");
            var cost = await buyer.RetailReportAsync(new(null, "supplier", warehouse.Id, null, null), false, default);
            var received = Assert.Single(cost.Table!.Rows);
            Assert.Equal(product.Sku, received.Sku);
            Assert.Equal(4, received.Quantity);
            Assert.Equal(70_000, received.GrossKurus);
            Assert.Equal("Ort. 175,00 ₺ / adet", received.Status);
            var demand = await buyer.RetailReportAsync(new(null, "demand", warehouse.Id, null, null), false, default);
            Assert.DoesNotContain(demand.Metrics, m => m.Label.Contains("tahmini", StringComparison.Ordinal));
            await DeniedAsync(buyer, "supplier", shop.Id);

            var catalog = await seller.RetailReportAsync(new(null, "products", null, null, null), false, default);
            Assert.NotEmpty(catalog.Table!.Rows);
            Assert.All(catalog.Table.Rows, row => Assert.True(row.Available > 0));
            var calls = provider.Calls;
            var chart = await seller.SizeGuideAsync(new(shop.Id, product.CategoryId, "Gömlek", 175, 75, 100, null, null,
                null, SizeGuideFit.Regular, true), default);
            Assert.Equal("chart", chart.Evidence);
            Assert.Equal(product.Sku, chart.Recommendation?.Sku);
            Assert.Equal(calls, provider.Calls);
            var export = await cashier.RetailReportAsync(new(null, "receipts", shop.Id, null, null, true), true, default);
            Assert.NotNull(export.Table!.Brand);
            Assert.Equal("local", export.Mode);
            Assert.Equal(calls, provider.Calls);

            using var unavailableOptions = new RetailOptionsFailure(server.CreateHandler());
            using var recoveryHttp = new HttpClient(unavailableOptions) { BaseAddress = server.HttpsAddress, Timeout = TimeSpan.FromSeconds(8) };
            var recoveryClient = new StaffApiClient(recoveryHttp);
            await recoveryClient.SignInAsync(true, new("Retail.Owner", pwd));
            var gallery = Environment.GetEnvironmentVariable("SFI_PHASE16_EVIDENCE");
            var shortcuts = new[] { "performance", "review", "mix", "products", "receipts", "stock", "supplier" };
            var slugs = new[] { "manager", "assistant-manager", "department", "seller", "cashier", "warehouse", "buyer" };
            var staff = new[] { (managerHttp, manager, owner) }.Concat(accounts.Take(6)).ToArray();
            await RunOnDesktopAsync(async () =>
            {
                using var appearance = DesktopAppearance.UseForTest(new DesktopAppearance(
                    Path.Combine(Path.GetTempPath(), "sfi-ai-" + Guid.NewGuid().ToString("N"))));
                using (var recovery = new RetailAssistantForm(recoveryClient, owner, null))
                {
                    recovery.Show();
                    await EventuallyAsync(() => Button(recovery, "Tekrar Dene").Visible, "assistant options unavailable");
                    Assert.False(Button(recovery, "Gönder").Enabled);
                    Click(recovery, "Tekrar Dene");
                    await EventuallyAsync(() => Button(recovery, "Gönder").Enabled, "assistant options recovered");
                    Assert.False(Button(recovery, "Tekrar Dene").Visible);
                    Field<MemoEdit>(recovery, "Asistan Sorusu").Text = "Mağaza performansını özetle.";
                    Click(recovery, "Gönder");
                    await EventuallyAsync(() => Elements(recovery).Any(c => c.Text.Contains("Rapor hazır", StringComparison.Ordinal)),
                        "assistant report after retry");
                    recovery.Close();
                }
                for (var i = 0; i < staff.Length; i++)
                {
                    var (_, client, profile) = staff[i];
                    using var shell = new StaffDashboard(client, profile);
                    shell.Show();
                    await HomeReadyAsync(shell);
                    NavigateRail(shell, "Yapay Zekâ Asistanı");
                    var form = await VisibleWorkspaceAsync<RetailAssistantForm>(shell);
                    var titles = await client.RetailOptionsAsync(default);
                    var title = Assert.Single(titles.Topics, t => t.Code == shortcuts[i]).Title;
                    var combo = Field<ComboBoxEdit>(form, "Önerilen Sorular");
                    await EventuallyAsync(() => combo.Properties.Items.Contains(title) && Button(form, "Gönder").Enabled, "retail topic loaded");
                    var editor = Field<MemoEdit>(form, "Asistan Sorusu");
                    Assert.Empty(editor.Text);
                    editor.Text = "Serbest soru";
                    combo.SelectedIndex = combo.Properties.Items.IndexOf(title);
                    Assert.Equal("Serbest soru", editor.Text);
                    Click(form, "Soruyu Ekle");
                    Assert.Equal(titles.Topics.Single(t => t.Title == title).Question, editor.Text);
                    Field<CheckEdit>(form, "Gemini ile önerileri sırala").Checked = false;
                    Click(form, "Gönder");
                    await EventuallyAsync(() => Elements(form).Any(c => c.Text.Contains("Rapor hazır", StringComparison.Ordinal)), "retail report shown");
                    Assert.Contains("Asistan", Field<RichTextBox>(form, "Asistan Konuşması").Text);
                    Assert.Equal(i == 3, Button(form, "Beden Rehberi").Enabled);
                    AssertButtonsFit(shell);
                    foreach (var option in Elements(form).OfType<CheckEdit>().Where(c => c.Visible))
                        Assert.True(option.Width >= TextRenderer.MeasureText(option.Text, CrimsonTheme.Body).Width + CrimsonTheme.IconSize);
                    await EvidenceAsync(gallery, slugs[i], shell);
                    if (i is 0 or 4)
                    {
                        CrimsonTheme.Apply(true);
                        await EvidenceAsync(gallery, slugs[i] + "-dark", shell);
                        CrimsonTheme.Apply(false);
                    }
                    shell.Close();
                }

                using var document = new MemoryStream();
                ReportForm.ExportPdf(export.Table, "Sentetik asistan raporu", document);
                Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(document.ToArray()[..5]));
            }, TimeSpan.FromMinutes(3));
            Assert.Equal(2, await db.Set<RegisterSale>().CountAsync());
            Assert.Equal(936, await db.Stocks.SumAsync(x => x.OnHand));
            Assert.Equal(2, await db.Set<PurchaseOrder>().CountAsync());

            async Task ReceiveAsync(int quantity, long unitCost, string document)
            {
                var order = await Purchase(buyer, "/purchase-orders", new SavePurchaseOrder(null, vendor.Supplier.Id,
                    warehouse.Id, today, null, null, [new(product.Id, quantity, unitCost)]));
                var path = $"/purchase-orders/{order.Id}";
                order = await Purchase(buyer, path + "/submit", new PurchaseOrderCommand(order.Version));
                order = await Purchase(manager, path + "/approve", new PurchaseOrderCommand(order.Version));
                order = await Purchase(buyer, path + "/order", new PurchaseOrderCommand(order.Version));
                await Purchase(depot, path + "/receipts", new PurchaseOrderCommand(order.Version, Document: document,
                    Lines: [new(product.Id, quantity)]));
            }

            Task<PurchaseResult> Purchase(StaffApiClient client, string path, object command) =>
                client.CommandAsync<PurchaseResult>(HttpMethod.Post, path, command, Guid.NewGuid());

            async Task<SaleResult> SellAsync(StaffApiClient sales, StaffApiClient register, int site, int quantity)
            {
                var picked = await db.Stocks.Where(x => x.LocationId == site && x.OnHand - x.Reserved >= quantity)
                    .OrderBy(x => x.ProductId).Select(x => x.ProductId).FirstAsync();
                var draft = await sales.CommandAsync<SaleResult>(HttpMethod.Post, "/sales/requests",
                    new SaveSaleRequest(null, site, [new(picked, quantity)]), Guid.NewGuid());
                var path = $"/sales/requests/{draft.RequestId}";
                var queued = await sales.CommandAsync<SaleResult>(HttpMethod.Post, path + "/send", new SaleCommand(draft.Version), Guid.NewGuid());
                return await register.CommandAsync<SaleResult>(HttpMethod.Post, path + "/confirm", new SaleCommand(queued.Version), Guid.NewGuid());
            }
        }
        finally
        {
            foreach (var item in accounts) item.Http.Dispose();
        }

        async Task<(HttpClient Http, StaffApiClient Client, StaffProfile Profile)> AddAsync(int role, string label, int site, string? alias = null)
        {
            var http = server.CreateClient();
            try
            {
                var client = new StaffApiClient(http);
                var name = $"Retail.{alias ?? role.ToString()}";
                await client.RegisterAsync(new("Deneme " + label, name, null, role, site, pwd, pwd));
                var pending = Assert.Single(await manager.GetAsync<StaffRequest[]>("/staff/requests"), x => x.Username == name);
                await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{pending.Id}/decision", new DecideAccount(true, role, [site], null));
                var profile = await client.SignInAsync(false, new(name, pwd));
                return (http, client, profile);
            }
            catch { http.Dispose(); throw; }
        }
    }

    private static async Task DeniedAsync(StaffApiClient client, string topic, int? location = null)
    {
        var result = await Assert.ThrowsAsync<StaffApiException>(() =>
            client.RetailReportAsync(new(null, topic, location, null, null), false, default));
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
    }

    private sealed class RetailOptionsFailure(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private bool _fail = true;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            if (_fail && request.RequestUri?.AbsolutePath == "/api/v1/assistant/retail/options")
            {
                _fail = false;
                throw new HttpRequestException("Synthetic connection failure");
            }

            return base.SendAsync(request, stop);
        }
    }

    private sealed class RetailProviderFixture : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string LastPayload { get; private set; } = "";
        public string Reply { get; set; } = """{"advice":[2,1]}""";
        public bool Offline { get; set; }
        public bool Delay { get; set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Calls++;
            LastPayload = await request.Content!.ReadAsStringAsync(stop);
            if (Offline) throw new HttpRequestException("Synthetic offline provider");
            if (Delay) await Task.Delay(Timeout.Infinite, stop);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = Reply } } } } } })
            };
        }
    }
}
