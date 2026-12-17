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

public sealed class SalesTests
{
    private const string Admin = "SFI_V3_SALES_TEST_CONNECTION";
    private const string Runtime = "SFI_V3_SALES_RUNTIME_CONNECTION";
    private const string Orders = "/sales/requests";

    [SalesFact]
    [Trait("Phase", "07")]
    [Trait("Area", "Sales")]
    [Trait("Case", "V3-T18")]
    [Trait("Case", "V3-T19")]
    [Trait("Case", "V3-T20")]
    public async Task CheckoutAndReturnsReconcileTheLedgerAcrossRacesAndLostResponses()
    {
        var admin = Connection(Admin, out var database);
        var runtime = Connection(Runtime, out var runtimeDatabase);
        Assert.Equal(database, runtimeDatabase);
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, admin);
        await using var db = new InventoryDbContext(options.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));
        await db.Database.ExecuteSqlRawAsync("""
            GRANT USAGE ON SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT SELECT ON ALL TABLES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT EXECUTE ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) TO sfi_v3_runtime;
            GRANT INSERT ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StoreAuthority",sfi_v3."AuditLogs",
                sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",sfi_v3."UserLocationAssignments",sfi_v3."UserPermissions",
                sfi_v3."SaleOrders",sfi_v3."SaleOrderLines",sfi_v3."RegisterSales",sfi_v3."RegisterSaleLines",sfi_v3."SaleSlips",
                sfi_v3."SaleRefunds",sfi_v3."SaleRefundLines",sfi_v3."SalesEvents" TO sfi_v3_runtime;
            GRANT INSERT ("ProductId","LocationId","Reference","Kind","Before","After","Delta","ActorUserId","OccurredAt","Reason","Document","OriginalMovementId")
                ON sfi_v3."StockMovements" TO sfi_v3_runtime;
            GRANT UPDATE ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",
                sfi_v3."UserPermissions" TO sfi_v3_runtime;
            GRANT UPDATE ("OnHand") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."SaleOrders" TO sfi_v3_runtime;
            GRANT UPDATE ("Quantity","QuotedKurus","QuotedOnHand","QuotedReserved") ON sfi_v3."SaleOrderLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","UpdatedAt","Number","DecidedBy") ON sfi_v3."SaleRefunds" TO sfi_v3_runtime;
            GRANT UPDATE ("MovementId") ON sfi_v3."SaleRefundLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Result") ON sfi_v3."SalesEvents" TO sfi_v3_runtime;
            GRANT DELETE ON sfi_v3."SaleOrderLines",sfi_v3."UserLocationAssignments" TO sfi_v3_runtime;
            GRANT USAGE ON ALL SEQUENCES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            """);

        var dept = await db.Set<InventoryLocation>().AsNoTracking().FirstAsync(x => x.Kind == LocationKind.Department);
        var outsideSite = await db.Set<InventoryLocation>().AsNoTracking().Where(x => x.Kind == LocationKind.Department)
            .OrderByDescending(x => x.Id).FirstAsync();
        var products = await db.Stocks.AsNoTracking().Where(x => x.LocationId == dept.Id && x.OnHand >= 3)
            .OrderBy(x => x.ProductId).Select(x => x.Product).Take(4).ToArrayAsync();
        var a = products[0];
        var b = products[1];
        var last = products[2];
        var reserved = products[3];
        await using var api = await TestApi.StartAsync("Development", runtime);
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(25));
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync("Örnek Yönetici", "Sale.Owner", password, password, default);
        using var owner = api.CreateClient();
        using var owner2 = api.CreateClient();
        using var anon = api.CreateClient();
        await LoginAsync(owner, "Sale.Owner", password, true);
        await LoginAsync(owner2, "Sale.Owner", password, true);
        using var seller = await RegisterAsync(4, dept.Id, "Sale.Seller");
        using var cashier = await RegisterAsync(5, dept.Id, "Sale.Cashier");
        using var cashier2 = await RegisterAsync(5, dept.Id, "Sale.Cashier2");
        using var outside = await RegisterAsync(5, outsideSite.Id, "Sale.Other");
        using var assistant = await RegisterAsync(2, dept.Id, "Sale.Assistant");
        using var deptStaff = await RegisterAsync(3, dept.Id, "Sale.Department");
        await ExpectAsync(anon, HttpMethod.Get, Orders, HttpStatusCode.Unauthorized);
        await ExpectAsync(deptStaff, HttpMethod.Get, Orders, HttpStatusCode.Forbidden);
        await ExpectAsync(seller, HttpMethod.Get, Orders + $"/products?locationId={outsideSite.Id}&q={a.Sku}", HttpStatusCode.Forbidden);
        var match = await GetAsync<SaleProduct[]>(seller, Orders + $"/products?locationId={dept.Id}&q={a.Barcode}");
        Assert.Equal(a.Id, match[0].Id);
        match = await GetAsync<SaleProduct[]>(seller, Orders + $"/products?locationId={dept.Id}&q={a.Sku}");
        Assert.Equal(a.Id, match[0].Id);

        await AdjustAsync(a.Id, 6, "test-retail-main-inventory");
        var original = await TotalStockAsync();
        var draft = await NewAsync([new(a.Id, 1), new(last.Id, 1)]);
        var route = Orders + "/" + draft.RequestId;
        await ExpectAsync(cashier, HttpMethod.Get, route, HttpStatusCode.NotFound);
        draft = await DataAsync<SaleResult>(seller, HttpMethod.Put, route, new SaveSaleRequest(draft.Version, dept.Id, [new(a.Id, 3), new(b.Id, 2)]));
        var sent = await ActAsync(seller, route, "send", draft.Version);
        Assert.Equal(original, await TotalStockAsync());
        await ExpectAsync(seller, HttpMethod.Post, route + "/confirm", HttpStatusCode.Forbidden, new SaleCommand(sent.Version));
        await ExpectAsync(outside, HttpMethod.Get, route, HttpStatusCode.NotFound);
        Assert.Single((await GetAsync<PageResult<SaleRequestRow>>(cashier, Orders + "?status=Queued")).Items);

        var newPrice = a.SalePriceKurus + 113;
        await db.Products.Where(p => p.Id == a.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.SalePriceKurus, newPrice));
        await AdjustAsync(b.Id, 1, "test-sale-quote-stock");
        var stale = await ActAsync(cashier, route, "confirm", sent.Version);
        Assert.Equal(SaleStatus.NeedsReview, stale.Status);
        Assert.Null(stale.SaleId);
        var changes = await GetAsync<SaleRequestDetail>(cashier, route);
        Assert.All(changes.Items, x => Assert.True(x.Changed));
        Assert.Equal(newPrice, changes.Items.Single(x => x.ProductId == a.Id).CurrentKurus);
        sent = await ActAsync(seller, route, "send", stale.Version);
        Assert.Equal(original + 1, await TotalStockAsync());

        var commitKey = Guid.NewGuid();
        using (var pg = new NpgsqlConnection(admin))
        {
            await pg.OpenAsync();
            await using var lockCommand = new NpgsqlCommand("SELECT pg_advisory_lock(2751482, 2)", pg);
            await lockCommand.ExecuteNonQueryAsync();
            try
            {
                var cts = new CancellationTokenSource();
                using (cts)
                {
                    var interrupted = SendAsync(cashier, HttpMethod.Post, route + "/confirm", new SaleCommand(sent.Version), commitKey, cts.Token);
                    await using var waiter = new NpgsqlCommand("SELECT EXISTS (SELECT 1 FROM pg_locks WHERE locktype='advisory' AND NOT granted AND classid=2751482 AND objid=2)", pg);
                    var blocked = false;
                    for (var i = 0; i < 50 && !blocked; i++)
                    {
                        blocked = (bool)(await waiter.ExecuteScalarAsync())!;
                        if (!blocked) await Task.Delay(35);
                    }
                    Assert.True(blocked, "Checkout must reach PostgreSQL without obtaining the transaction lock.");
                    cts.Cancel();
                    await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await interrupted);
                }
            }
            finally
            {
                await using var unlock = new NpgsqlCommand("SELECT pg_advisory_unlock(2751482, 2)", pg);
                await unlock.ExecuteNonQueryAsync();
            }
        }
        Assert.Equal(0, await db.Set<RegisterSale>().CountAsync());
        Assert.Equal(original + 1, await TotalStockAsync());

        var race = await Task.WhenAll(
            StatusAsync(cashier, HttpMethod.Post, route + "/confirm", new SaleCommand(sent.Version), commitKey),
            StatusAsync(cashier2, HttpMethod.Post, route + "/confirm", new SaleCommand(sent.Version)));
        Assert.Single(race, x => x == HttpStatusCode.OK);
        Assert.Single(race, x => x == HttpStatusCode.Conflict);
        var saleRow = await GetAsync<SaleRequestDetail>(cashier, route);
        Assert.Equal(SaleStatus.Completed, saleRow.Request.Status);
        var saleId = saleRow.Request.SaleId!.Value;
        var receiptPath = $"/sales/{saleId}/receipt";
        var receipt = await GetAsync<SaleReceipt>(cashier, receiptPath);
        Assert.Equal(3 * newPrice + 2 * b.SalePriceKurus, receipt.GrossKurus);
        Assert.Equal(receipt.GrossKurus, receipt.NetKurus);
        Assert.Equal(original + 1 - 5, await TotalStockAsync());
        Assert.Equal(1, await db.Set<SaleSlip>().CountAsync());
        await ExpectAsync(outside, HttpMethod.Get, receiptPath, HttpStatusCode.NotFound);
        await ExpectAsync(seller, HttpMethod.Get, receiptPath, HttpStatusCode.NotFound);
        await db.Products.Where(p => p.Id == a.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.SalePriceKurus, newPrice + 200));
        Assert.Equal(receipt.GrossKurus, (await GetAsync<SaleReceipt>(cashier, receiptPath)).GrossKurus);

        var cancelled = await QueueAsync([new(a.Id, 1)]);
        var beforeCancel = await TotalStockAsync();
        cancelled = await ActAsync(seller, Orders + "/" + cancelled.RequestId, "cancel", cancelled.Version, "Müşteri vazgeçti");
        Assert.Equal(SaleStatus.Cancelled, cancelled.Status);
        Assert.Equal(beforeCancel, await TotalStockAsync());

        var reservedOnHand = await db.Stocks.Where(s => s.ProductId == reserved.Id && s.LocationId == dept.Id).Select(s => s.OnHand).SingleAsync();
        var protectedOrder = await QueueAsync([new(reserved.Id, 1)]);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE sfi_v3."InventoryStocks" SET "Reserved"={reservedOnHand} WHERE "ProductId"={reserved.Id} AND "LocationId"={dept.Id}
            """);
        protectedOrder = await ActAsync(cashier, Orders + "/" + protectedOrder.RequestId, "confirm", protectedOrder.Version);
        Assert.Equal(SaleStatus.NeedsReview, protectedOrder.Status);
        Assert.Equal(beforeCancel, await TotalStockAsync());

        var onHand = await db.Stocks.Where(s => s.ProductId == last.Id && s.LocationId == dept.Id).Select(s => s.OnHand).SingleAsync();
        await AdjustAsync(last.Id, 1 - onHand, "test-retail-last");
        var x = await QueueAsync([new(last.Id, 1)]);
        var y = await QueueAsync([new(last.Id, 1)]);
        var fits = await Task.WhenAll(ActAsync(cashier, Orders + "/" + x.RequestId, "confirm", x.Version),
            ActAsync(cashier2, Orders + "/" + y.RequestId, "confirm", y.Version));
        Assert.Single(fits, z => z.Status == SaleStatus.Completed);
        Assert.Single(fits, z => z.Status == SaleStatus.NeedsReview);

        var rollback = await NewAsync([new(a.Id, 1), new(b.Id, 1)]);
        await AdjustAsync(b.Id, 1, $"retail:{rollback.RequestId}:{b.Id}");
        var rbPath = Orders + "/" + rollback.RequestId;
        rollback = await ActAsync(seller, rbPath, "send", rollback.Version);
        var beforeRollback = await TotalStockAsync();
        await ExpectAsync(cashier, HttpMethod.Post, rbPath + "/confirm", HttpStatusCode.Conflict, new SaleCommand(rollback.Version));
        Assert.Equal(beforeRollback, await TotalStockAsync());
        Assert.Null((await GetAsync<SaleRequestDetail>(cashier, rbPath)).Request.SaleId);

        var finalOrder = await QueueAsync([new(a.Id, 1)]);
        var finalPath = Orders + "/" + finalOrder.RequestId + "/confirm";
        var responseKey = Guid.NewGuid();
        var confirmation = new SaleCommand(finalOrder.Version);
        // The server commits before response headers. Intentionally discard the response body and drop connections.
        using (var discarded = await SendAsync(cashier, HttpMethod.Post, finalPath, confirmation, responseKey))
            Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
        await api.StopAsync();
        await api.RestartAsync();
        var recovered = await DataAsync<SaleResult>(cashier, HttpMethod.Post, finalPath, confirmation, responseKey);
        Assert.NotNull(recovered.ReceiptNumber);
        Assert.Equal(recovered, await DataAsync<SaleResult>(cashier, HttpMethod.Post, finalPath, confirmation, responseKey));
        await ExpectAsync(cashier, HttpMethod.Post, finalPath, HttpStatusCode.Conflict, confirmation with { Reason = "Farklı içerik" }, responseKey);
        Assert.Equal(1, await db.Set<RegisterSale>().CountAsync(s => s.OrderId == finalOrder.RequestId));

        var rpath = $"/sales/{saleId}/returns";
        var ra = receipt.Items.Single(l => l.ProductId == a.Id);
        var rb = receipt.Items.Single(l => l.ProductId == b.Id);
        var beforeReturn = await TotalStockAsync();
        await ExpectAsync(seller, HttpMethod.Post, rpath, HttpStatusCode.NotFound,
            new OpenSaleReturn([new(ra.Id, 1, ReturnCondition.Sellable)], "Test"));
        var first = await DataAsync<SaleResult>(cashier, HttpMethod.Post, rpath, new OpenSaleReturn(
            [new(ra.Id, 1, ReturnCondition.Sellable), new(ra.Id, 1, ReturnCondition.Damaged)], "Beden ve hasar"));
        Assert.Equal(beforeReturn, await TotalStockAsync());
        var firstPath = "/sales/returns/" + first.ReturnId;
        var assistantId = (await GetAsync<StaffProfile>(assistant, "/me")).Id;
        await ExpectAsync(owner, HttpMethod.Post, "/staff/delegations", HttpStatusCode.NoContent,
            new GrantDelegation(assistantId, SalesPermissions.Review, dept.Id, DateTimeOffset.UtcNow.AddDays(1)));
        await ExpectAsync(assistant, HttpMethod.Post, firstPath + "/approve", HttpStatusCode.Forbidden, new SaleCommand(first.Version));
        first = await DataAsync<SaleResult>(assistant, HttpMethod.Post, firstPath + "/recommend", new SaleCommand(first.Version, "Onay önerilir", true));
        var approveKey = Guid.NewGuid();
        var approval = new SaleCommand(first.Version, "İade onayı");
        first = await DataAsync<SaleResult>(owner, HttpMethod.Post, firstPath + "/approve", approval, approveKey);
        Assert.Equal(ReturnStatus.Approved, first.ReturnState);
        Assert.Equal(first, await DataAsync<SaleResult>(owner, HttpMethod.Post, firstPath + "/approve", approval, approveKey));
        Assert.Equal(beforeReturn + 1, await TotalStockAsync());
        Assert.Equal(0, (await db.Movements.SingleAsync(m => m.Kind == StockMovementKind.DamagedReturn)).Delta);
        var returned = await GetAsync<SaleReturnDetail>(cashier, firstPath);
        Assert.Equal(2 * newPrice, returned.Return.TotalKurus);
        Assert.NotNull(returned.Return.Number);

        await ExpectAsync(cashier, HttpMethod.Post, rpath, HttpStatusCode.Conflict,
            new OpenSaleReturn([new(ra.Id, 2, ReturnCondition.Sellable)], "Fazla"));
        var refused = await DataAsync<SaleResult>(cashier, HttpMethod.Post, rpath,
            new OpenSaleReturn([new(rb.Id, 1, ReturnCondition.Sellable)], "Müşteri talebi"));
        refused = await ActAsync(owner, "/sales/returns/" + refused.ReturnId, "reject", refused.Version, "İade koşulu sağlanmadı");
        Assert.Equal(ReturnStatus.Rejected, refused.ReturnState);
        var rest = await DataAsync<SaleResult>(cashier, HttpMethod.Post, rpath, new OpenSaleReturn(
            [new(ra.Id, 1, ReturnCondition.Sellable), new(rb.Id, 2, ReturnCondition.Sellable)], "Kalan kalemler"));
        var duplicate = await DataAsync<SaleResult>(cashier, HttpMethod.Post, rpath, new OpenSaleReturn(
            [new(rb.Id, 1, ReturnCondition.Sellable)], "Çakışan açık talep"));
        rest = await ActAsync(owner, "/sales/returns/" + rest.ReturnId, "approve", rest.Version, "Tam iade");
        Assert.Equal(ReturnStatus.Approved, rest.ReturnState);
        await ExpectAsync(owner, HttpMethod.Post, "/sales/returns/" + duplicate.ReturnId + "/approve", HttpStatusCode.Conflict,
            new SaleCommand(duplicate.Version, "Çakışma testi"));
        var net = await GetAsync<SaleReceipt>(cashier, receiptPath);
        Assert.Equal(0, net.NetKurus);
        Assert.False(net.CanRequestReturn);
        Assert.Equal(receipt.GrossKurus, net.ReturnedKurus);
        Assert.Equal(beforeReturn + 4, await TotalStockAsync());
        Assert.Equal(4, await db.Movements.Where(m => m.Kind == StockMovementKind.RetailReturn).SumAsync(m => m.Delta));
        Assert.Equal(3, await db.AuditLogs.CountAsync(log => log.Action == "sales-confirm" && log.Reference.StartsWith("SF-")));
        var grant = (await GetAsync<DelegationRow[]>(owner, "/staff/delegations")).Single(x => x.UserId == assistantId);
        await ExpectAsync(owner, HttpMethod.Post, $"/staff/delegations/{grant.Id}/revocation", HttpStatusCode.NoContent);
        await ExpectAsync(assistant, HttpMethod.Get, firstPath, HttpStatusCode.Forbidden);

        Task<SaleResult> NewAsync(SaleQuantity[] lines) =>
            DataAsync<SaleResult>(seller, HttpMethod.Post, Orders, new SaveSaleRequest(null, dept.Id, lines));

        async Task<SaleResult> QueueAsync(SaleQuantity[] lines)
        {
            var opened = await NewAsync(lines);
            return await ActAsync(seller, Orders + "/" + opened.RequestId, "send", opened.Version);
        }

        Task<long> TotalStockAsync() => db.Stocks.SumAsync(s => (long)s.OnHand);

        async Task AdjustAsync(int product, int delta, string reference)
        {
            db.ChangeTracker.Clear();
            var stock = await db.Stocks.SingleAsync(s => s.ProductId == product && s.LocationId == dept.Id);
            db.Movements.Add(StockMovement.Adjust(stock, delta, reference, 1, DateTimeOffset.UtcNow, "Stok sınaması", null, null));
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }

        async Task<HttpClient> RegisterAsync(int role, int site, string username)
        {
            await ExpectAsync(anon, HttpMethod.Post, "/auth/registrations", HttpStatusCode.Accepted,
                new RegisterEmployee("Örnek Personel", username, null, role, site, password, password));
            var request = (await GetAsync<StaffRequest[]>(owner, "/staff/requests")).Single(x => x.Username == username);
            await ExpectAsync(owner, HttpMethod.Post, $"/staff/requests/{request.Id}/decision", HttpStatusCode.NoContent,
                new DecideAccount(true, role, [site], null));
            var client = api.CreateClient();
            await LoginAsync(client, username, password, false);
            return client;
        }
    }

    private static Task<SaleResult> ActAsync(HttpClient client, string path, string action, uint version, string? reason = null) =>
        DataAsync<SaleResult>(client, HttpMethod.Post, path + "/" + action, new SaleCommand(version, reason));

    private static string Connection(string variable, out string database)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(variable), true, out var result, out var dbName)
            && dbName!.StartsWith("sfi_v3_test_sales_", StringComparison.Ordinal));
        database = dbName!;
        return result!;
    }

    private static async Task LoginAsync(HttpClient client, string user, string password, bool manager)
    {
        using var response = await client.PostAsJsonAsync(manager ? "/api/v1/auth/management/login" : "/api/v1/auth/personnel/login",
            new StaffLogin(user, password));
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

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? input, Guid? key,
        CancellationToken stop = default)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (input is not null) request.Content = JsonContent.Create(input);
        request.Headers.Add("Idempotency-Key", (key ?? Guid.NewGuid()).ToString("D"));
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stop);
    }

    private sealed class SalesFactAttribute : FactAttribute
    {
        public SalesFactAttribute()
        {
            if (new[] { Admin, Runtime }.Any(x => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(x))))
                Skip = "Dedicated isolated sales database connections are required.";
        }
    }
}
