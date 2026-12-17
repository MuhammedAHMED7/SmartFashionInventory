using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Xml.Linq;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class OperationsTests
{
    private const string Admin = "SFI_V3_OPERATIONS_TEST_CONNECTION";
    private const string Runtime = "SFI_V3_OPERATIONS_RUNTIME_CONNECTION";

    [OperationsFact]
    [Trait("Phase", "08")]
    [Trait("Area", "Operations")]
    [Trait("Case", "V3-T21")]
    [Trait("Case", "V3-T22")]
    public async Task OutboxRealtimeReportsAndExportsRespectCurrentScope()
    {
        var admin = Connection(Admin, out var database);
        var runtime = Connection(Runtime, out var runtimeName);
        Assert.Equal(database, runtimeName);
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
                sfi_v3."SaleRefunds",sfi_v3."SaleRefundLines",sfi_v3."SalesEvents",sfi_v3."Notifications",sfi_v3."NotificationRecipients" TO sfi_v3_runtime;
            GRANT INSERT ("ProductId","LocationId","Reference","Kind","Before","After","Delta","ActorUserId","OccurredAt","Reason","Document","OriginalMovementId")
                ON sfi_v3."StockMovements" TO sfi_v3_runtime;
            GRANT UPDATE ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",sfi_v3."UserPermissions" TO sfi_v3_runtime;
            GRANT UPDATE ("OnHand") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."SaleOrders" TO sfi_v3_runtime;
            GRANT UPDATE ("Quantity","QuotedKurus","QuotedOnHand","QuotedReserved") ON sfi_v3."SaleOrderLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","UpdatedAt","Number","DecidedBy") ON sfi_v3."SaleRefunds" TO sfi_v3_runtime;
            GRANT UPDATE ("MovementId") ON sfi_v3."SaleRefundLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Result") ON sfi_v3."SalesEvents" TO sfi_v3_runtime;
            GRANT UPDATE ("NextAttemptAt","Attempts","ErrorCode","MaterializedAt","CompletedAt") ON sfi_v3."NoticeOutbox" TO sfi_v3_runtime;
            GRANT UPDATE ("ReadAt") ON sfi_v3."NotificationRecipients" TO sfi_v3_runtime;
            GRANT DELETE ON sfi_v3."UserLocationAssignments",sfi_v3."SaleOrderLines" TO sfi_v3_runtime;
            GRANT USAGE ON ALL SEQUENCES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            """);
        var shop = await db.Set<InventoryLocation>().Where(l => l.Kind == LocationKind.Department).OrderBy(l => l.Id).FirstAsync();
        var other = await db.Set<InventoryLocation>().Where(l => l.Kind == LocationKind.Department).OrderByDescending(l => l.Id).FirstAsync();
        var chosen = await db.Stocks.AsNoTracking().Where(s => s.LocationId == shop.Id && s.OnHand - s.Reserved >= 3 &&
            s.OnHand - s.Reserved > s.LowStockThreshold).OrderBy(s => s.ProductId).Select(s => s.Product).FirstAsync();
        await db.Products.Where(p => p.Id == chosen.Id).ExecuteUpdateAsync(q => q
            .SetProperty(p => p.Name, "=1+1 Örnek Ürün").SetProperty(p => p.NameKey, "=1+1 örnek ürün")
            .SetProperty(p => p.SalePriceKurus, 12_345));

        var control = new[] { "--Notifications:WorkerEnabled=false" };
        await using var api = await TestApi.StartAsync("Development", runtime, settings: control);
        var pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(26));
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync("Örnek Yönetici", "Ops.Owner", pass, pass, default);
        using var owner = api.CreateClient();
        using var anon = api.CreateClient();
        await LoginAsync(owner, "Ops.Owner", true);
        using var seller = api.CreateClient();
        using var cashier = api.CreateClient();
        using var cashier2 = api.CreateClient();
        using var outsider = api.CreateClient();
        var sellerSession = await AddAsync(seller, "Ops.Seller", 4, shop.Id);
        var cash = await AddAsync(cashier, "Ops.Cashier", 5, shop.Id);
        var cash2 = await AddAsync(cashier2, "Ops.Cashier2", 5, shop.Id);
        await AddAsync(outsider, "Ops.Other", 5, other.Id);
        Assert.NotNull(sellerSession.AccessToken);

        await using (var discarded = await db.Database.BeginTransactionAsync())
        {
            db.AuditLogs.Add(new AuditLog { Action = "employee-assigned", Reference = $"identity:{cash.Profile.Id}",
                ActorUserId = cash.Profile.Id, LocationId = shop.Id, OccurredAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            await discarded.RollbackAsync();
        }
        db.ChangeTracker.Clear();
        Assert.Equal(0, await db.Set<Notice>().CountAsync());
        var retained = await db.Set<NoticeOutbox>().CountAsync();
        Assert.Equal(8, retained);
        control[0] = "--Notifications:WorkerEnabled=true";
        await api.StopAsync();
        await api.RestartAsync();
        await UntilAsync(async () => await db.Set<NoticeOutbox>().CountAsync(o => o.CompletedAt.HasValue) == retained);
        Assert.Equal(retained, await db.Set<Notice>().CountAsync());

        var signal1 = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var signal2 = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var closed2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hub1 = Hub(api, cash.AccessToken);
        await using var hub2 = Hub(api, cash2.AccessToken);
        using var sub1 = hub1.On<int>("NoticeChanged", id => signal1.TrySetResult(id));
        using var sub2 = hub2.On<int>("NoticeChanged", id => signal2.TrySetResult(id));
        hub2.Closed += _ => { closed2.TrySetResult(); return Task.CompletedTask; };
        await hub1.StartAsync();
        await hub2.StartAsync();

        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var draft = await PostAsync<SaleResult>(seller, "/sales/requests", new SaveSaleRequest(null, shop.Id, [new(chosen.Id, 2)]));
        Phase11VerificationTests.Measure("Sale draft command", 36, 1, [System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds]);
        var route = $"/sales/requests/{draft.RequestId}";
        started = System.Diagnostics.Stopwatch.GetTimestamp();
        var queued = await PostAsync<SaleResult>(seller, route + "/send", new SaleCommand(draft.Version));
        var noticeId = await signal1.Task.WaitAsync(TimeSpan.FromSeconds(12));
        var firstSignal = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        Assert.Equal(noticeId, await signal2.Task.WaitAsync(TimeSpan.FromSeconds(12)));
        Phase11VerificationTests.Measure("Sale send to SignalR", 36, 2,
            [firstSignal, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds]);
        var first = await GetAsync<PageResult<NoticeRow>>(cashier, "/notifications?kind=sales-send");
        Assert.Equal(noticeId, Assert.Single(first.Items).Id);
        Assert.Empty((await GetAsync<PageResult<NoticeRow>>(outsider, "/notifications?kind=sales-send")).Items);
        await ExpectedAsync(outsider, HttpMethod.Get, $"/notifications/{noticeId}/target", HttpStatusCode.NotFound);
        Assert.Equal(route, (await GetAsync<NoticeDocument>(cashier, $"/notifications/{noticeId}/target")).Path);
        await ExpectedAsync(cashier, HttpMethod.Post, $"/notifications/{noticeId}/read", HttpStatusCode.NoContent, new { });
        Assert.NotNull(Assert.Single((await GetAsync<PageResult<NoticeRow>>(cashier, "/notifications?kind=sales-send")).Items).ReadAt);
        Assert.Null(Assert.Single((await GetAsync<PageResult<NoticeRow>>(cashier2, "/notifications?kind=sales-send")).Items).ReadAt);
        Assert.Equal(2, await db.Set<NoticeRecipient>().CountAsync(r => r.NoticeId == noticeId &&
            (r.UserId == cash.Profile.Id || r.UserId == cash2.Profile.Id)));

        // Requeue delivery of a committed, already materialized event to verify retry deduplication.
        var outboxId = await db.Set<Notice>().Where(n => n.Id == noticeId).Select(n => n.OutboxId).SingleAsync();
        await db.Set<NoticeOutbox>().Where(x => x.Id == outboxId).ExecuteUpdateAsync(update => update
            .SetProperty(x => x.CompletedAt, (DateTimeOffset?)null).SetProperty(x => x.NextAttemptAt, DateTimeOffset.UtcNow));
        await UntilAsync(() => db.Set<NoticeOutbox>().AnyAsync(x => x.Id == outboxId && x.CompletedAt != null));
        Assert.Equal(1, await db.Set<Notice>().CountAsync(n => n.OutboxId == outboxId));

        await hub1.StopAsync();
        started = System.Diagnostics.Stopwatch.GetTimestamp();
        var sale = await PostAsync<SaleResult>(cashier, route + "/confirm", new SaleCommand(queued.Version));
        Phase11VerificationTests.Measure("Sale confirmation command", 36, 1, [System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds]);
        var receipt = await GetAsync<SaleReceipt>(cashier, $"/sales/{sale.SaleId}/receipt");
        var refund = await PostAsync<SaleResult>(cashier, $"/sales/{sale.SaleId}/returns",
            new OpenSaleReturn([new ReturnLineInput(receipt.Items[0].Id, 1, ReturnCondition.Sellable)], "Deneme iadesi"));
        await PostAsync<SaleResult>(owner, $"/sales/returns/{refund.ReturnId}/approve", new SaleCommand(refund.Version));
        await UntilAsync(async () => (await GetAsync<PageResult<NoticeRow>>(cashier, "/notifications?kind=sales-confirm")).Total == 1);
        await hub1.StartAsync();
        Assert.Single((await GetAsync<PageResult<NoticeRow>>(cashier, "/notifications?kind=sales-confirm&unread=true")).Items);
        await ExpectedAsync(owner, HttpMethod.Put, $"/staff/employees/{cash2.Profile.Id}/assignment", HttpStatusCode.NoContent,
            new AssignEmployee(5, [other.Id]));
        await closed2.Task.WaitAsync(TimeSpan.FromSeconds(12));
        var changedSession = await LoginAsync(cashier2, "Ops.Cashier2", false);
        await ExpectedAsync(cashier2, HttpMethod.Get, $"/notifications/{noticeId}/target", HttpStatusCode.NotFound);
        await using var movedHub = Hub(api, changedSession.AccessToken);
        var movedClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        movedHub.Closed += _ => { movedClosed.TrySetResult(); return Task.CompletedTask; };
        await movedHub.StartAsync();
        await ExpectedAsync(owner, HttpMethod.Put, $"/staff/employees/{cash2.Profile.Id}/suspension", HttpStatusCode.NoContent,
            new SetEmployeeSuspension(true));
        await movedClosed.Task.WaitAsync(TimeSpan.FromSeconds(12));
        await using var deniedHub = Hub(api, changedSession.AccessToken);
        await Assert.ThrowsAsync<HttpRequestException>(() => deniedHub.StartAsync());

        var stocks = await GetAsync<ReportPage>(cashier, $"/reports/stock?locationId={shop.Id}");
        var physical = await db.Stocks.Where(x => x.LocationId == shop.Id).SumAsync(x => (long)x.OnHand);
        Assert.Equal(physical, stocks.Rows.Sum(x => x.Quantity));
        var movement = await GetAsync<ReportPage>(owner, $"/reports/movements?locationId={shop.Id}&productId={chosen.Id}");
        Assert.Contains(movement.Rows, x => x.Status == "Kasa satışı" && x.Quantity == -2);
        Assert.Contains(movement.Rows, x => x.Status == "Satış iadesi" && x.Quantity == 1);
        await ExpectedAsync(cashier, HttpMethod.Get, $"/reports/stock?locationId={other.Id}", HttpStatusCode.Forbidden);
        await ExpectedAsync(cashier, HttpMethod.Get, $"/reports/stock/export?format=csv&locationId={other.Id}", HttpStatusCode.Forbidden);
        await ExpectedAsync(cashier, HttpMethod.Get, "/reports/net-sales/export?format=xlsx", HttpStatusCode.Forbidden);
        Assert.False((await GetAsync<ReportPage>(cashier, "/reports/sales")).Financial);

        var dashboard = await GetAsync<OperationsDashboard>(owner, "/reports/dashboard");
        Assert.Equal(24_690, dashboard.Metrics.Single(m => m.Label == "Brüt Satış").Value);
        Assert.Equal(12_345, dashboard.Metrics.Single(m => m.Label == "İade Tutarı").Value);
        Assert.Equal(12_345, dashboard.Metrics.Single(m => m.Label == "Net Satış").Value);
        Assert.DoesNotContain((await GetAsync<OperationsDashboard>(cashier, "/reports/dashboard")).Metrics, x => x.Money);
        var summary = await GetAsync<ReportPage>(owner, "/reports/net-sales");
        Assert.Equal(12_345, summary.Rows.Sum(x => x.NetKurus));
        Assert.Equal(1, summary.Rows.Sum(x => x.Quantity));
        Assert.Single(await GetAsync<TrendPoint[]>(owner, "/reports/sales-by-category/trend"));
        var available = await GetAsync<ReportOptions>(owner, "/reports/options");
        Assert.Equal(31, available.Reports.Length);
        foreach (var report in available.Reports)
        {
            var data = await GetAsync<ReportPage>(owner, "/reports/" + report.Code);
            Assert.InRange(data.Rows.Length, 0, Math.Min(50, data.Total));
            if (report.Code is "sales-daily" or "sales-weekly" or "sales-monthly" or "net-sales")
                Assert.Equal(12_345L, data.Rows.Sum(row => row.NetKurus));
            if (report.Code is "sales-by-product" or "sales-by-location" or "sales-by-category")
                Assert.Equal(24_690L, data.Rows.Sum(row => row.GrossKurus));
            if (report.Code == "stock-by-location")
                Assert.Equal(await db.Stocks.SumAsync(stock => (long)stock.OnHand), data.Rows.Sum(row => row.Quantity));
        }

        using var csvResponse = await owner.GetAsync("/api/v1/reports/sales/export?format=csv");
        Assert.Equal(HttpStatusCode.OK, csvResponse.StatusCode);
        var content = await csvResponse.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 239, 187, 191 }, content[..3]);
        var csv = System.Text.Encoding.UTF8.GetString(content);
        Assert.Contains("'=1+1 Örnek Ürün", csv);
        Assert.Contains("246,90", csv);
        using var workbook = new ZipArchive(new MemoryStream(await owner.GetByteArrayAsync("/api/v1/reports/sales/export?format=xlsx")));
        using var sheet = workbook.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = XDocument.Load(sheet);
        var standard = (XNamespace)"http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        Assert.Empty(xml.Descendants(standard + "f"));
        Assert.Contains(xml.Descendants(standard + "t"), n => n.Value == "=1+1 Örnek Ürün" &&
            n.Parent?.Parent?.Attribute("t")?.Value == "inlineStr");
        Assert.Equal(24_690, (await GetAsync<ReportPage>(owner, "/reports/sales/export?format=pdf")).Rows.Sum(x => x.GrossKurus));

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE sfi_v3."InventoryStocks" SET "LowStockThreshold"="OnHand"-"Reserved" WHERE "ProductId"={chosen.Id} AND "LocationId"={shop.Id}
            """);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE sfi_v3."InventoryStocks" SET "LowStockThreshold"="LowStockThreshold"+1 WHERE "ProductId"={chosen.Id} AND "LocationId"={shop.Id}
            """);
        Assert.Equal(1, await db.Set<NoticeOutbox>().CountAsync(x => x.Action == "inventory-low" && x.SiteId == shop.Id &&
            x.Reference == $"inventory:product:{chosen.Id}"));
        Assert.Empty(await db.Set<Notice>().GroupBy(n => n.OutboxId).Where(g => g.Count() > 1).Select(g => g.Key).ToArrayAsync());

        async Task<StaffSession> LoginAsync(HttpClient client, string user, bool manager)
        {
            var session = await PostAsync<StaffSession>(client, manager ? "/auth/management/login" : "/auth/personnel/login", new StaffLogin(user, pass));
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            return session;
        }
        async Task<StaffSession> AddAsync(HttpClient client, string user, int role, int location)
        {
            await ExpectedAsync(anon, HttpMethod.Post, "/auth/registrations", HttpStatusCode.Accepted,
                new RegisterEmployee("Örnek Personel", user, null, role, location, pass, pass));
            var pending = (await GetAsync<StaffRequest[]>(owner, "/staff/requests")).Single(r => r.Username == user);
            await ExpectedAsync(owner, HttpMethod.Post, $"/staff/requests/{pending.Id}/decision", HttpStatusCode.NoContent,
                new DecideAccount(true, role, [location], null));
            return await LoginAsync(client, user, false);
        }
    }

    private static HubConnection Hub(TestApi host, string token) => new HubConnectionBuilder()
        .WithUrl(new Uri(host.HttpsAddress, "/hubs/notifications"), HttpTransportType.LongPolling, options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            options.HttpMessageHandlerFactory = original => { original.Dispose(); return host.CreateHandler(); };
        }).Build();

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        var until = DateTimeOffset.UtcNow.AddSeconds(16);
        do
        {
            if (await condition()) return;
            await Task.Delay(150);
        } while (DateTimeOffset.UtcNow < until);
        Assert.Fail("Expected notifications did not reach their durable state.");
    }

    private static string Connection(string variable, out string name)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(variable), true, out var result, out var database)
            && database!.StartsWith("sfi_v3_test_operations_", StringComparison.Ordinal));
        name = database!;
        return result!;
    }

    private static Task<T> GetAsync<T>(HttpClient h, string path) => DataAsync<T>(h, HttpMethod.Get, path);
    private static Task<T> PostAsync<T>(HttpClient h, string path, object value) => DataAsync<T>(h, HttpMethod.Post, path, value);
    private static async Task<T> DataAsync<T>(HttpClient h, HttpMethod method, string path, object? value = null)
    {
        using var res = await SendAsync(h, method, path, value);
        Assert.True(res.IsSuccessStatusCode, $"{method} {path}: {(int)res.StatusCode}.");
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }
    private static async Task ExpectedAsync(HttpClient h, HttpMethod method, string path, HttpStatusCode status, object? value = null)
    {
        using var res = await SendAsync(h, method, path, value);
        Assert.Equal(status, res.StatusCode);
    }
    private static async Task<HttpResponseMessage> SendAsync(HttpClient h, HttpMethod method, string path, object? value)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (value is not null) request.Content = JsonContent.Create(value);
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        return await h.SendAsync(request);
    }

    private sealed class OperationsFactAttribute : FactAttribute
    {
        public OperationsFactAttribute()
        {
            if (new[] { Admin, Runtime }.Any(k => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(k))))
                Skip = "Dedicated isolated operations database connections are required.";
        }
    }
}
