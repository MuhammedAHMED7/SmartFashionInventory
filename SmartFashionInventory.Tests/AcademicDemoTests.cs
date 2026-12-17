using System.Net;
using System.Net.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.IdentityUi;
using SmartFashionInventory.Presentation;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed partial class StaffWinFormsTests
{
    private const string DemoOwner = "SFI_ACADEMIC_DEMO_OWNER";
    private const string DemoRuntime = "SFI_ACADEMIC_DEMO_RUNTIME";
    private const string DemoSecretPrefix = "SFI_ACADEMIC_DEMO_PASSWORD_";
    private static readonly string[] DemoUsers = ["Demo.Yonetici", "Demo.Yardimci", "Demo.Reyon", "Demo.Satici", "Demo.Kasiyer", "Demo.Depo", "Demo.SatinAlma"];

    [AcademicDemoFact]
    [Trait("Phase", "12")]
    [Trait("Area", "AcademicDemo")]
    [Trait("Case", "V3-T28")]
    public async Task AcademicDemoUsesAllRolesAndRealWorkflows()
    {
        var ownerConnection = DemoConnection(DemoOwner, "sfi_v3_migrator");
        var runtimeConnection = DemoConnection(DemoRuntime, "sfi_v3_runtime");
        Assert.Equal(ownerConnection.Database, runtimeConnection.Database);
        Assert.Equal(ownerConnection.Port, runtimeConnection.Port);
        var config = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(config, ownerConnection.ConnectionString);
        await using var db = new InventoryDbContext(config.Options);
        Assert.Contains("20261214091959_NotificationsReportsV3", await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(await db.Set<User>().AnyAsync());
        Assert.Equal(936, await db.Stocks.SumAsync(x => x.OnHand));
        await using var api = await TestApi.StartAsync("Development", runtimeConnection.ConnectionString, settings: ["--Gemini:ApiKey="]);
        using var scope = api.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync(
            "Demo Mağaza Yöneticisi", DemoUsers[0], Credential(0), Credential(0), default);

        var clients = DemoUsers.Select(_ => api.CreateClient()).ToArray();
        try
        {
            var actors = clients.Select(http => new StaffApiClient(http)).ToArray();
            var profiles = new StaffProfile[actors.Length];
            var manager = actors[0];
            using var live = await clients[0].GetAsync("/health/live");
            using var ready = await clients[0].GetAsync("/health/ready");
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
            Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
            profiles[0] = await manager.SignInAsync(true, new StaffLogin(DemoUsers[0], Credential(0)));
            var choices = await manager.RegistrationOptionsAsync();
            var shop = choices.Locations.First(site => site.Kind == 2);
            var warehouse = choices.Locations.Single(site => site.Kind == 1);

            foreach (var role in choices.Roles)
            {
                var index = role.Id - 1;
                var site = role.Id is 6 or 7 ? warehouse : shop;
                await actors[index].RegisterAsync(new RegisterEmployee("Demo " + role.Name, DemoUsers[index], null,
                    role.Id, site.Id, Credential(index), Credential(index)));
                var request = (await manager.GetAsync<StaffRequest[]>("/staff/requests")).Single(row => row.Username == DemoUsers[index]);
                await manager.SendAsync(HttpMethod.Post, $"/staff/requests/{request.Id}/decision",
                    new DecideAccount(true, role.Id, [site.Id], "Sunum hesabı"));
                profiles[index] = await actors[index].SignInAsync(false, new StaffLogin(DemoUsers[index], Credential(index)));
                Assert.Equal(role.Id, profiles[index].Role.Id);
            }
            Assert.Equal(7, profiles.Select(x => x.Role.Id).Distinct().Count());

            var imageIds = await db.Products.AsNoTracking().OrderBy(x => x.NameKey).ThenBy(x => x.Id).Take(12)
                .Select(x => x.Id).ToArrayAsync();
            for (var index = 0; index < imageIds.Length; index++)
                await manager.SendAsync(HttpMethod.Put, $"/catalog/variants/{imageIds[index]}/image", new ProductImagePayload(ProductSamplePng(index)));

            var saleItems = await db.Stocks.AsNoTracking().Where(x => x.LocationId == shop.Id && x.OnHand > 3 &&
                db.Stocks.Any(warehouseStock => warehouseStock.ProductId == x.ProductId && warehouseStock.LocationId == warehouse.Id))
                .OrderBy(x => x.ProductId).Select(x => x.ProductId).Take(2).ToArrayAsync();
            Assert.Equal(2, saleItems.Length);
            var a = saleItems[0];
            var b = saleItems[1];

            var department = actors[2];
            var seller = actors[3];
            var cashier = actors[4];
            var depot = actors[5];
            var buyer = actors[6];
            var requestDraft = new OpenStockRequest(warehouse.Id, shop.Id, "Vitrin için ürün talebi", [new(a, 4), new(b, 2)]);
            var transfer = await Transfer(department, "/stock-requests", requestDraft);
            var transferRoute = $"/stock-requests/{transfer.Id}";
            transfer = await Transfer(department, transferRoute + "/submit", new StockRequestCommand(transfer.Version));
            transfer = await Transfer(depot, transferRoute + "/decision", new StockRequestCommand(transfer.Version, Lines: [new(a, 4), new(b, 2)]));
            transfer = await Transfer(depot, transferRoute + "/prepare", new StockRequestCommand(transfer.Version));
            transfer = await Transfer(depot, transferRoute + "/shipments", new StockRequestCommand(transfer.Version,
                Reference: "DEMO-SEVK-01", Lines: [new(a, 4), new(b, 2)]));
            var shipment = Assert.Single((await depot.GetAsync<StockRequestDetail>(transferRoute)).Batches);
            transfer = await Transfer(department, transferRoute + "/receipts", new StockRequestCommand(transfer.Version,
                Reference: "DEMO-TESLIM-01", ShipmentId: shipment.Id, Lines: [new(a, 2), new(b, 1)]));
            Assert.Equal(TransferStatus.PartlyReceived, transfer.Status);

            var supplier = await buyer.PostAsync<SupplierDetail>("/suppliers",
                new SaveSupplier(null, "DEMO-TED-01", "Örnek Anadolu Tekstil", null, null, null, null, null, null, null, true));
            await buyer.PostAsync<SupplierDetail>("/suppliers",
                new SaveSupplier(null, "DEMO-TED-02", "Örnek Ege Kumaş", null, null, null, null, null, null, null, true));
            var purchase = await Purchase(buyer, "/purchase-orders", new SavePurchaseOrder(null, supplier.Supplier.Id, warehouse.Id,
                DateOnly.FromDateTime(DateTime.Today), null, "Vitrin yenileme", [new(a, 5, 13_000), new(b, 3, 15_000)]));
            var purchaseRoute = $"/purchase-orders/{purchase.Id}";
            purchase = await Purchase(buyer, purchaseRoute + "/submit", new PurchaseOrderCommand(purchase.Version));
            purchase = await Purchase(manager, purchaseRoute + "/approve", new PurchaseOrderCommand(purchase.Version));
            purchase = await Purchase(buyer, purchaseRoute + "/order", new PurchaseOrderCommand(purchase.Version));
            purchase = await Purchase(depot, purchaseRoute + "/receipts",
                new PurchaseOrderCommand(purchase.Version, Document: "DEMO-MAL-01", Lines: [new(a, 3), new(b, 1)]));
            Assert.Equal(PurchaseStatus.PartlyReceived, purchase.Status);

            var sale = await Sale(seller, "/sales/requests", new SaveSaleRequest(null, shop.Id, [new(a, 2), new(b, 1)]));
            var saleRoute = $"/sales/requests/{sale.RequestId}";
            sale = await Sale(seller, saleRoute + "/send", new SaleCommand(sale.Version));
            sale = await Sale(cashier, saleRoute + "/confirm", new SaleCommand(sale.Version));
            Assert.Equal(SaleStatus.Completed, sale.Status);
            var receipt = await cashier.GetAsync<SaleReceipt>($"/sales/{sale.SaleId}/receipt");
            var requested = await Sale(cashier, $"/sales/{sale.SaleId}/returns",
                new OpenSaleReturn([new ReturnLineInput(receipt.Items.First().Id, 1, ReturnCondition.Sellable)], "Sunum için örnek iade"));
            var approved = await Sale(manager, $"/sales/returns/{requested.ReturnId}/approve", new SaleCommand(requested.Version));
            Assert.Equal(ReturnStatus.Approved, approved.ReturnState);
            var queue = await Sale(seller, "/sales/requests", new SaveSaleRequest(null, shop.Id, [new(a, 1)]));
            Assert.Equal(SaleStatus.Queued, (await Sale(seller, $"/sales/requests/{queue.RequestId}/send", new SaleCommand(queue.Version))).Status);
            await Transfer(department, "/stock-requests", requestDraft with { Note = "Canlı demo taslağı" });

            var reports = await manager.GetAsync<OperationsDashboard>("/reports/dashboard");
            Assert.Contains(reports.Metrics, metric => metric.Label == "Net Satış" && metric.Value > 0);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!await db.Set<Notice>().AnyAsync(n => n.Kind == "sales-confirm") && timer.Elapsed < TimeSpan.FromSeconds(12))
                await Task.Delay(150);
            Assert.True(await db.Set<Notice>().AnyAsync(n => n.Kind == "sales-confirm"));
            Assert.Equal(7, await db.Set<User>().CountAsync());

            var appearance = Path.Combine(Path.GetTempPath(), $"sfi-academic-ui-{Guid.NewGuid():N}");
            await RunOnDesktopAsync(async () =>
            {
                using var localAppearance = DesktopAppearance.UseForTest(new DesktopAppearance(appearance));
                using var publicHttp = api.CreateClient();
                using var connection = new ServerConnectionForm(new DesktopApiClient(publicHttp), new StaffApiClient(publicHttp));
                connection.Show();
                await EventuallyAsync(() => Button(connection, "Personel Girişi").Enabled, "academic demo HTTPS");
                Console.WriteLine("V3-T28: WinForms connection screen ready.");
                connection.Hide();
                for (var index = 0; index < profiles.Length; index++)
                {
                    using var window = new StaffDashboard(actors[index], profiles[index], new DesktopApiClient(clients[index]));
                    Console.WriteLine($"V3-T28: opening role {index + 1}.");
                    window.Show();
                    await HomeReadyAsync(window);
                    window.Close();
                }
            }, TimeSpan.FromMinutes(2));
            Console.WriteLine("V3-T28: actual HTTPS, seven role dashboards, catalog media, transfer, receipt, sale, refund, reports and notices passed.");
        }
        finally { foreach (var http in clients) http.Dispose(); }
    }

    private static Task<StockRequestResult> Transfer(StaffApiClient actor, string route, object value) =>
        actor.CommandAsync<StockRequestResult>(HttpMethod.Post, route, value, Guid.NewGuid());
    private static Task<PurchaseResult> Purchase(StaffApiClient actor, string route, object value) =>
        actor.CommandAsync<PurchaseResult>(HttpMethod.Post, route, value, Guid.NewGuid());
    private static Task<SaleResult> Sale(StaffApiClient actor, string route, object value) =>
        actor.CommandAsync<SaleResult>(HttpMethod.Post, route, value, Guid.NewGuid());

    private static string Credential(int index) =>
        Environment.GetEnvironmentVariable(DemoSecretPrefix + (index + 1)) ?? throw new InvalidOperationException("Missing private demo credential.");

    private static NpgsqlConnectionStringBuilder DemoConnection(string key, string role)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(key), true, out var safe, out var database));
        Assert.Matches(@"^sfi_v3_test_academic_[a-f0-9]{10}$", database!);
        var connection = new NpgsqlConnectionStringBuilder(safe);
        Assert.Equal("127.0.0.1", connection.Host);
        Assert.Equal(role, connection.Username);
        return connection;
    }

    private sealed class AcademicDemoFactAttribute : InteractiveWinFormsFactAttribute
    {
        public AcademicDemoFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DemoOwner)) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DemoRuntime)))
                Skip = "The separately provisioned academic demo database is required.";
        }
    }
}
