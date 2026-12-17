using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class PurchasingTests
{
    private const string Admin = "SFI_V3_PURCHASE_TEST_CONNECTION";
    private const string Runtime = "SFI_V3_PURCHASE_RUNTIME_CONNECTION";
    private const string Orders = "/purchase-orders";
    private const string Suppliers = "/suppliers";

    [PurchaseFact]
    [Trait("Phase", "06")]
    [Trait("Area", "Purchasing")]
    [Trait("Case", "V3-T17")]
    public async Task AuthorizedPurchasesReconcileSupplierReceiptsAndTheStockLedger()
    {
        var admin = Connection(Admin, out var database);
        var runtime = Connection(Runtime, out var runtimeDatabase);
        Assert.Equal(database, runtimeDatabase);
        var opts = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(opts, admin);
        await using var db = new InventoryDbContext(opts.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));
        await db.Database.ExecuteSqlRawAsync("""
            GRANT USAGE ON SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT SELECT ON ALL TABLES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT EXECUTE ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) TO sfi_v3_runtime;
            GRANT INSERT ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StoreAuthority",sfi_v3."AuditLogs",
                sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",sfi_v3."UserLocationAssignments",sfi_v3."UserPermissions",
                sfi_v3."Suppliers",sfi_v3."PurchaseOrders",sfi_v3."PurchaseOrderLines",sfi_v3."PurchaseReceipts",
                sfi_v3."PurchaseReceiptLines",sfi_v3."PurchaseEvents",sfi_v3."InventoryStocks",sfi_v3."InventoryAdjustments" TO sfi_v3_runtime;
            GRANT INSERT ("ProductId","LocationId","Reference","Kind","Before","After","Delta","ActorUserId","OccurredAt","Reason","Document","OriginalMovementId")
                ON sfi_v3."StockMovements" TO sfi_v3_runtime;
            GRANT UPDATE ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",
                sfi_v3."UserPermissions" TO sfi_v3_runtime;
            GRANT UPDATE ("Code","Company","CompanyKey","Contact","Phone","Email","Address","TaxNumber","TaxOffice","Note","IsActive","UpdatedAt")
                ON sfi_v3."Suppliers" TO sfi_v3_runtime;
            GRANT UPDATE ("SupplierId","WarehouseId","OrderDate","ExpectedDate","Note","Status","ApprovedBy","UpdatedAt")
                ON sfi_v3."PurchaseOrders" TO sfi_v3_runtime;
            GRANT UPDATE ("Requested","Approved","Received","Cancelled","UnitCostKurus") ON sfi_v3."PurchaseOrderLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Result") ON sfi_v3."PurchaseEvents" TO sfi_v3_runtime;
            GRANT UPDATE ("OnHand") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","DecidedBy","DecidedAt","DecisionKey","DecisionReason","MovementId","ResultOnHand")
                ON sfi_v3."InventoryAdjustments" TO sfi_v3_runtime;
            GRANT DELETE ON sfi_v3."UserLocationAssignments",sfi_v3."PurchaseOrderLines" TO sfi_v3_runtime;
            GRANT USAGE ON ALL SEQUENCES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            """);
        var source = await db.Set<InventoryLocation>().AsNoTracking().SingleAsync(x => x.Kind == LocationKind.Warehouse);
        var department = await db.Set<InventoryLocation>().AsNoTracking().FirstAsync(x => x.Kind == LocationKind.Department);
        var other = new InventoryLocation { Code = "TEST-WH", Name = "Örnek İkinci Depo", Kind = LocationKind.Warehouse };
        db.Add(other);
        await db.SaveChangesAsync();

        await using var api = await TestApi.StartAsync("Development", runtime);
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync("Örnek Yönetici", "Purchase.Owner", secret, secret, default);
        using var owner = api.CreateClient();
        using var owner2 = api.CreateClient();
        using var anonymous = api.CreateClient();
        await LoginAsync(owner, "Purchase.Owner", secret, true);
        await LoginAsync(owner2, "Purchase.Owner", secret, true);
        await ExpectAsync(anonymous, HttpMethod.Get, Orders, HttpStatusCode.Unauthorized);
        using var buyer = await EmployeeAsync(7, source.Id, "Purchase.Buyer");
        using var depot = await EmployeeAsync(6, source.Id, "Purchase.Depot");
        using var depot2 = await EmployeeAsync(6, source.Id, "Purchase.Depot2");
        using var outside = await EmployeeAsync(6, other.Id, "Purchase.Outside");
        using var assistant = await EmployeeAsync(2, source.Id, "Purchase.Assistant");
        using var section = await EmployeeAsync(3, department.Id, "Purchase.Section");
        using var seller = await EmployeeAsync(4, department.Id, "Purchase.Seller");
        using var cashier = await EmployeeAsync(5, department.Id, "Purchase.Cashier");
        foreach (var denied in new[] { section, seller, cashier, assistant })
            await ExpectAsync(denied, HttpMethod.Get, Orders, HttpStatusCode.Forbidden);
        await ExpectAsync(depot, HttpMethod.Get, Suppliers, HttpStatusCode.Forbidden);

        var input = new SaveSupplier(null, "sfi-ör", "Işık Örme", null, null, null, null, "1234567890", null, null, true);
        await ExpectAsync(buyer, HttpMethod.Post, Suppliers, HttpStatusCode.BadRequest, input);
        input = input with { Code = "SFI-01", Phone = "+90 555 000 0000", Email = "purchasing@example.invalid" };
        var supplier = await DataAsync<SupplierDetail>(buyer, HttpMethod.Post, Suppliers, input);
        var supplierPath = Suppliers + "/" + supplier.Supplier.Id;
        await ExpectAsync(buyer, HttpMethod.Post, Suppliers, HttpStatusCode.Conflict, input with { Code = "SFI-02" });
        await ExpectAsync(buyer, HttpMethod.Put, supplierPath, HttpStatusCode.Conflict,
            input with { ExpectedVersion = unchecked(supplier.Version + 1) });
        supplier = await DataAsync<SupplierDetail>(buyer, HttpMethod.Put, supplierPath, input with
        {
            ExpectedVersion = supplier.Version, Contact = "Örnek Yetkili", TaxOffice = "Test Vergi Dairesi"
        });
        Assert.Equal("Örnek Yetkili", supplier.Supplier.Contact);
        Assert.Single((await GetAsync<PageResult<SupplierRow>>(buyer, Suppliers + "?q=" + Uri.EscapeDataString("ışık"))).Items);

        var products = await db.Products.AsNoTracking().OrderBy(x => x.Id).Take(3).ToArrayAsync();
        var a = products[0].Id;
        var b = products[1].Id;
        var baseline = await TotalStockAsync();
        var proposed = new SavePurchaseOrder(null, supplier.Supplier.Id, source.Id, new DateOnly(2026, 12, 14),
            new DateOnly(2026, 12, 20), "Kış ürünleri", [new(a, 6, 1999), new(b, 5, 99_901)]);
        await ExpectAsync(buyer, HttpMethod.Post, Orders, HttpStatusCode.Forbidden, proposed with { WarehouseId = other.Id });
        await ExpectAsync(buyer, HttpMethod.Post, Orders, HttpStatusCode.BadRequest, proposed with { Lines = [new(a, 1, -1)] });
        var createKey = Guid.NewGuid();
        var created = await DataAsync<PurchaseResult>(buyer, HttpMethod.Post, Orders, proposed, createKey);
        Assert.Equal(created, await DataAsync<PurchaseResult>(buyer, HttpMethod.Post, Orders, proposed, createKey));
        var route = Orders + "/" + created.Id;
        await ExpectAsync(depot, HttpMethod.Get, route, HttpStatusCode.NotFound);
        var edited = await DataAsync<PurchaseResult>(buyer, HttpMethod.Put, route, proposed with
        {
            ExpectedVersion = created.Version, Lines = [new(a, 4, 1999), new(products[2].Id, 1, 2001)]
        });
        edited = await DataAsync<PurchaseResult>(buyer, HttpMethod.Put, route, proposed with { ExpectedVersion = edited.Version });
        var draft = await GetAsync<PurchaseOrderDetail>(buyer, route);
        Assert.Equal(2, draft.Items.Length);
        Assert.Equal(511_499L, draft.Order.OrderedTotalKurus);
        var current = await ActAsync(buyer, route, "submit", edited.Version);
        await ExpectAsync(buyer, HttpMethod.Put, route, HttpStatusCode.Conflict, proposed with { ExpectedVersion = current.Version });
        await ExpectAsync(outside, HttpMethod.Get, route, HttpStatusCode.NotFound);

        var assistantId = (await GetAsync<StaffProfile>(assistant, "/me")).Id;
        await ExpectAsync(owner, HttpMethod.Post, "/staff/delegations", HttpStatusCode.NoContent,
            new GrantDelegation(assistantId, PurchasePermissions.Review, source.Id, DateTimeOffset.UtcNow.AddDays(1)));
        await ExpectAsync(assistant, HttpMethod.Post, route + "/approve", HttpStatusCode.Forbidden, new PurchaseOrderCommand(current.Version));
        current = await ActAsync(assistant, route, "recommendations", current.Version, "Onay önerilir", recommendation: true);
        Assert.True((await GetAsync<PurchaseOrderDetail>(assistant, route)).History.Last().RecommendedApproval);
        var decision = new PurchaseOrderCommand(current.Version, "Kısmi onay", Lines: [new(a, 5), new(b, 4)]);
        var races = await Task.WhenAll(StatusAsync(owner, HttpMethod.Post, route + "/approve", decision),
            StatusAsync(owner2, HttpMethod.Post, route + "/approve", decision));
        Assert.Single(races, x => x == HttpStatusCode.OK);
        Assert.Single(races, x => x == HttpStatusCode.Conflict);
        var approved = await GetAsync<PurchaseOrderDetail>(owner, route);
        Assert.Equal(PurchaseStatus.Approved, approved.Order.Status);
        Assert.Equal(409_599L, approved.Order.ApprovedTotalKurus);
        Assert.Equal(baseline, await TotalStockAsync());
        await ExpectAsync(depot, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            new PurchaseOrderCommand(approved.Version, Document: "BEFORE-ORDER", Lines: [new(a, 1)]));
        current = await ActAsync(buyer, route, "order", approved.Version);
        Assert.Equal(baseline, await TotalStockAsync());

        var rejected = await DataAsync<PurchaseResult>(buyer, HttpMethod.Post, Orders, proposed);
        var rejectedPath = Orders + "/" + rejected.Id;
        rejected = await ActAsync(buyer, rejectedPath, "submit", rejected.Version);
        await ExpectAsync(owner, HttpMethod.Post, rejectedPath + "/reject", HttpStatusCode.BadRequest, new PurchaseOrderCommand(rejected.Version));
        rejected = await ActAsync(owner, rejectedPath, "reject", rejected.Version, "Sezon kapandı");
        Assert.Equal(PurchaseStatus.Rejected, rejected.Status);

        var archive = await DataAsync<SupplierDetail>(buyer, HttpMethod.Put, supplierPath, input with { ExpectedVersion = supplier.Version, Active = false });
        await ExpectAsync(buyer, HttpMethod.Post, Orders, HttpStatusCode.BadRequest, proposed);
        Assert.Equal(2, (await GetAsync<PageResult<PurchaseOrderRow>>(buyer, Orders + "?supplierId=" + supplier.Supplier.Id)).Total);
        Assert.False((await GetAsync<SupplierDetail>(buyer, supplierPath)).Supplier.Active);

        current = await ActAsync(depot, route, "differences", current.Version, "Eksik kutu", "FARK-1", [new(a, 1)]);
        await ExpectAsync(outside, HttpMethod.Post, route + "/receipts", HttpStatusCode.NotFound,
            new PurchaseOrderCommand(current.Version, Document: "WRONG-SITE", Lines: [new(a, 1)]));
        await ExpectAsync(depot, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            new PurchaseOrderCommand(current.Version, Document: "OVER", Lines: [new(a, 1), new(b, 5)]));
        Assert.Equal(baseline, await TotalStockAsync());

        var rollbackFixture = await db.Stocks.Include(x => x.Product).Include(x => x.Location)
            .SingleAsync(x => x.ProductId == b && x.LocationId == source.Id);
        db.Movements.Add(StockMovement.Adjust(rollbackFixture, 1, $"purchase:{created.Id}:{b}:ROLLBACK", 1, DateTimeOffset.UtcNow,
            "Çakışma testi", "TEST", null));
        await db.SaveChangesAsync();
        var beforeRollback = await TotalStockAsync();
        await ExpectAsync(depot, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            new PurchaseOrderCommand(current.Version, Document: "ROLLBACK", Lines: [new(a, 1), new(b, 1)]));
        Assert.Equal(beforeRollback, await TotalStockAsync());
        Assert.Empty((await GetAsync<PurchaseOrderDetail>(depot, route)).Receipts);

        var receiptKey = Guid.NewGuid();
        var receipt = new PurchaseOrderCommand(current.Version, "Kısmi teslim", "MAL-1", [new(a, 2), new(b, 1)]);
        var receivedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        current = await DataAsync<PurchaseResult>(depot, HttpMethod.Post, route + "/receipts", receipt, receiptKey);
        var firstReceiptMs = System.Diagnostics.Stopwatch.GetElapsedTime(receivedAt).TotalMilliseconds;
        Assert.Equal(PurchaseStatus.PartlyReceived, current.Status);
        Assert.Equal(beforeRollback + 3, await TotalStockAsync());
        await api.StopAsync();
        await api.RestartAsync();
        Assert.Equal(current, await DataAsync<PurchaseResult>(depot, HttpMethod.Post, route + "/receipts", receipt, receiptKey));
        await ExpectAsync(depot, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            receipt with { ExpectedVersion = current.Version });
        await ExpectAsync(depot, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            receipt with { Note = "Başka içerik" }, receiptKey);

        var finish = new PurchaseOrderCommand(current.Version, Document: "MAL-2", Lines: [new(a, 3), new(b, 3)]);
        races = await Task.WhenAll(StatusAsync(depot, HttpMethod.Post, route + "/receipts", finish),
            StatusAsync(depot2, HttpMethod.Post, route + "/receipts", finish));
        Assert.Single(races, x => x == HttpStatusCode.OK);
        Assert.Single(races, x => x == HttpStatusCode.Conflict);
        var completed = await GetAsync<PurchaseOrderDetail>(owner, route);
        Assert.Equal(PurchaseStatus.Completed, completed.Order.Status);
        Assert.Equal(0, completed.Order.Remaining);
        Assert.Equal(2, completed.Receipts.Length);
        Assert.Equal(409_599L, completed.Receipts.Sum(x => x.TotalKurus));
        Assert.Equal(beforeRollback + 9, await TotalStockAsync());
        Assert.Equal(products[0].SalePriceKurus, await db.Products.Where(x => x.Id == a).Select(x => x.SalePriceKurus).SingleAsync());
        Assert.Equal(9, await db.Movements.Where(x => x.Kind == StockMovementKind.PurchaseReceipt).SumAsync(x => x.Delta));
        Assert.Equal(2, await db.AuditLogs.CountAsync(x => x.Action == "purchase-receive" && x.Reference == completed.Order.Number));
        Assert.Single(completed.History.Where(x => x.Action == PurchaseAction.ReportDifference).SelectMany(x => x.Differences));

        supplier = await DataAsync<SupplierDetail>(buyer, HttpMethod.Put, supplierPath, input with { ExpectedVersion = archive.Version });
        Assert.True(supplier.Supplier.Active);
        var remaining = await DataAsync<PurchaseResult>(buyer, HttpMethod.Post, Orders, proposed);
        var remainingPath = Orders + "/" + remaining.Id;
        remaining = await ActAsync(buyer, remainingPath, "submit", remaining.Version);
        remaining = await ActAsync(owner, remainingPath, "approve", remaining.Version);
        remaining = await ActAsync(buyer, remainingPath, "order", remaining.Version);
        await ExpectAsync(depot, HttpMethod.Post, remainingPath + "/receipts", HttpStatusCode.Conflict,
            new PurchaseOrderCommand(remaining.Version, Document: "MAL-1", Lines: [new(a, 1)]));
        receivedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        remaining = await ActAsync(depot, remainingPath, "receipts", remaining.Version, document: "MAL-3", lines: [new(a, 1)]);
        Phase11VerificationTests.Measure("Purchase receipt command", 36, 1,
            [firstReceiptMs, System.Diagnostics.Stopwatch.GetElapsedTime(receivedAt).TotalMilliseconds]);
        remaining = await ActAsync(owner, remainingPath, "cancel", remaining.Version, "Kalan ürün iptal");
        var closed = await GetAsync<PurchaseOrderDetail>(owner, remainingPath);
        Assert.Equal(PurchaseStatus.Cancelled, closed.Order.Status);
        Assert.Equal(10, closed.Items.Sum(x => x.Cancelled));
        Assert.Equal(1, Assert.Single(Assert.Single(closed.Receipts).Items).Quantity);

        var correctionLine = completed.Receipts[0].Items.Single(x => x.ProductId == a);
        var balance = await GetAsync<StockRow>(owner, $"/inventory/{source.Id}/balances/{a}");
        var adjustment = await DataAsync<StockAdjustmentRow>(owner, HttpMethod.Post, "/inventory/adjustments",
            new ProposeStockAdjustment(a, source.Id, -correctionLine.Quantity, "Teslimat düzeltmesi", "KARSI-1", correctionLine.MovementId,
                balance.Version));
        var correction = await DataAsync<StockAdjustmentRow>(owner, HttpMethod.Post, $"/inventory/adjustments/{adjustment.Id}/decision",
            new DecideStockAdjustment(true, "Onay"));
        var corrected = await GetAsync<PurchaseOrderDetail>(owner, route);
        Assert.Equal(correction.MovementId, corrected.Receipts[0].Items.Single(x => x.ProductId == a).CorrectionMovementId);
        Assert.Equal(409_599L, corrected.Receipts.Sum(x => x.TotalKurus));
        var receivedAmounts = await GetAsync<ReportPage>(owner, $"/reports/purchase-amounts?locationId={source.Id}");
        var actualAmounts = await db.Set<PurchaseReceiptLine>().SumAsync(x => x.Quantity * x.UnitCostKurus);
        Assert.Equal(actualAmounts, receivedAmounts.Rows.Sum(x => x.GrossKurus));
        Assert.Equal(await db.Set<PurchaseReceiptLine>().SumAsync(x => (long)x.Quantity), receivedAmounts.Rows.Sum(x => x.Quantity));

        var grant = (await GetAsync<DelegationRow[]>(owner, "/staff/delegations")).Single(x => x.UserId == assistantId);
        await ExpectAsync(owner, HttpMethod.Post, $"/staff/delegations/{grant.Id}/revocation", HttpStatusCode.NoContent);
        await ExpectAsync(assistant, HttpMethod.Get, route, HttpStatusCode.Forbidden);

        Task<long> TotalStockAsync() => db.Stocks.SumAsync(x => (long)x.OnHand);

        async Task<HttpClient> EmployeeAsync(int role, int site, string username)
        {
            await ExpectAsync(anonymous, HttpMethod.Post, "/auth/registrations", HttpStatusCode.Accepted,
                new RegisterEmployee("Örnek Personel", username, null, role, site, secret, secret));
            var request = (await GetAsync<StaffRequest[]>(owner, "/staff/requests")).Single(x => x.Username == username);
            await ExpectAsync(owner, HttpMethod.Post, $"/staff/requests/{request.Id}/decision", HttpStatusCode.NoContent,
                new DecideAccount(true, role, [site], null));
            var client = api.CreateClient();
            await LoginAsync(client, username, secret, false);
            return client;
        }
    }

    private static Task<PurchaseResult> ActAsync(HttpClient client, string path, string action, uint version, string? note = null,
        string? document = null, PurchaseQuantity[]? lines = null, bool? recommendation = null) =>
        DataAsync<PurchaseResult>(client, HttpMethod.Post, path + "/" + action, new PurchaseOrderCommand(version, note, document, lines, recommendation));

    private static string Connection(string variable, out string database)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(variable), true, out var cs, out var dbName)
            && dbName!.StartsWith("sfi_v3_test_purchase_", StringComparison.Ordinal));
        database = dbName!;
        return cs!;
    }

    private static async Task LoginAsync(HttpClient client, string username, string secret, bool owner)
    {
        using var response = await client.PostAsJsonAsync(owner ? "/api/v1/auth/management/login" : "/api/v1/auth/personnel/login",
            new StaffLogin(username, secret));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await response.Content.ReadFromJsonAsync<StaffSession>())!.AccessToken);
    }

    private static Task<T> GetAsync<T>(HttpClient client, string path) => DataAsync<T>(client, HttpMethod.Get, path);

    private static async Task<T> DataAsync<T>(HttpClient client, HttpMethod method, string path, object? input = null, Guid? key = null)
    {
        using var response = await SendAsync(client, method, path, input, key);
        Assert.True(response.IsSuccessStatusCode, $"{method} {path}: {(int)response.StatusCode}.");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task ExpectAsync(HttpClient client, HttpMethod method, string path, HttpStatusCode expected, object? input = null, Guid? key = null) =>
        Assert.Equal(expected, await StatusAsync(client, method, path, input, key));

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, HttpMethod method, string path, object? input, Guid? key = null)
    {
        using var response = await SendAsync(client, method, path, input, key);
        return response.StatusCode;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? input, Guid? key)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (input is not null) request.Content = JsonContent.Create(input);
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString("D"));
        return await client.SendAsync(request);
    }

    private sealed class PurchaseFactAttribute : FactAttribute
    {
        public PurchaseFactAttribute()
        {
            if (new[] { Admin, Runtime }.Any(x => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(x))))
                Skip = "Dedicated isolated purchase owner and runtime endpoints are required.";
        }
    }
}
