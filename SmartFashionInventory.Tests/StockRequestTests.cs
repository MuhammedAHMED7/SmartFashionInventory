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

public sealed class StockRequestTests
{
    private const string OwnerVariable = "SFI_V3_TRANSFER_TEST_CONNECTION";
    private const string RuntimeVariable = "SFI_V3_TRANSFER_RUNTIME_CONNECTION";
    private const string Path = "/stock-requests";

    [TransferFact]
    [Trait("Phase", "05")]
    [Trait("Area", "Transfers")]
    [Trait("Case", "V3-T15")]
    [Trait("Case", "V3-T16")]
    public async Task MultiLineTransferPreservesQuantitiesAcrossRacesAndReconciliation()
    {
        var admin = ReadConnection(OwnerVariable, out var target);
        var runtime = ReadConnection(RuntimeVariable, out var runtimeTarget);
        Assert.Equal(target, runtimeTarget);
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, admin);
        await using var db = new InventoryDbContext(options.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));

        // Runtime grants are applied only to the fresh, isolated test database.
        await db.Database.ExecuteSqlRawAsync("""
            GRANT USAGE ON SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT SELECT ON ALL TABLES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT EXECUTE ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) TO sfi_v3_runtime;
            GRANT INSERT ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StoreAuthority",sfi_v3."AuditLogs",
                sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",sfi_v3."UserLocationAssignments",sfi_v3."UserPermissions",
                sfi_v3."StockRequests",sfi_v3."StockRequestLines",sfi_v3."StockTransfers",sfi_v3."StockTransferLines",
                sfi_v3."StockRequestEvents",sfi_v3."InventoryStocks",sfi_v3."StockMovements" TO sfi_v3_runtime;
            GRANT UPDATE ON sfi_v3."Users",sfi_v3."EmployeeRequests",sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes",
                sfi_v3."UserPermissions" TO sfi_v3_runtime;
            GRANT UPDATE ("Status","UpdatedAt") ON sfi_v3."StockRequests" TO sfi_v3_runtime;
            GRANT UPDATE ("Approved","Shipped","Received","Cancelled","Returned","WrittenOff") ON sfi_v3."StockRequestLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Received","Settled","Reported") ON sfi_v3."StockTransferLines" TO sfi_v3_runtime;
            GRANT UPDATE ("Result") ON sfi_v3."StockRequestEvents" TO sfi_v3_runtime;
            GRANT UPDATE ("OnHand","Reserved") ON sfi_v3."InventoryStocks" TO sfi_v3_runtime;
            GRANT DELETE ON sfi_v3."UserLocationAssignments" TO sfi_v3_runtime;
            GRANT USAGE ON ALL SEQUENCES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            """);

        await using var api = await TestApi.StartAsync("Development", runtime);
        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(28));
        using (var scope = api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync("Test Yönetici", "Transfer.Owner", password, password, default);
        using var owner = api.CreateClient();
        using var anon = api.CreateClient();
        await SignInAsync(owner, "Transfer.Owner", password, true);
        await ExpectAsync(anon, HttpMethod.Get, Path, HttpStatusCode.Unauthorized);
        var sites = await GetAsync<TransferOptions>(owner, Path + "/options");
        var warehouse = Assert.Single(sites.Warehouses).Id;
        var dept = sites.Departments.First().Id;
        var outside = sites.Departments.Last().Id;
        using var section = await EmployeeAsync(3, dept, "Transfer.Section");
        using var section2 = await EmployeeAsync(3, dept, "Transfer.Section2");
        using var otherSection = await EmployeeAsync(3, outside, "Transfer.Other");
        using var depot = await EmployeeAsync(6, warehouse, "Transfer.Depot");
        using var assistant = await EmployeeAsync(2, dept, "Transfer.Assistant");
        using var seller = await EmployeeAsync(4, dept, "Transfer.Seller");
        using var cashier = await EmployeeAsync(5, dept, "Transfer.Cashier");
        using var buyer = await EmployeeAsync(7, warehouse, "Transfer.Buyer");
        foreach (var denied in new[] { assistant, seller, cashier, buyer })
            await ExpectAsync(denied, HttpMethod.Get, Path, HttpStatusCode.Forbidden);

        var products = await db.Stocks.AsNoTracking().Where(x => x.LocationId == warehouse && x.OnHand >= 10)
            .OrderBy(x => x.ProductId).Select(x => x.ProductId).Take(2).ToArrayAsync();
        var a = products[0];
        var b = products[1];
        var firstSource = await StockAsync(a, warehouse);
        var secondSource = await StockAsync(b, warehouse);
        var firstDest = await StockAsync(a, dept);
        var secondDest = await StockAsync(b, dept);
        var baseline = await db.Stocks.SumAsync(s => (long)s.OnHand);
        var opening = new OpenStockRequest(warehouse, dept, "Sezonluk stok", [new(a, 10), new(b, 6)]);
        await ExpectAsync(otherSection, HttpMethod.Post, Path, HttpStatusCode.Forbidden, opening);
        await ExpectAsync(section, HttpMethod.Post, Path, HttpStatusCode.BadRequest, opening with { Lines = [new(a, 1), new(a, 2)] });
        var createKey = Guid.NewGuid();
        var current = await PostAsync(section, Path, opening, createKey);
        Assert.Equal(current.Request.Id, (await PostAsync(section, Path, opening, createKey)).Request.Id);
        await ExpectAsync(section, HttpMethod.Post, Path, HttpStatusCode.Conflict, opening with { Note = "Farklı" }, createKey);
        var route = Path + "/" + current.Request.Id;
        Assert.Equal(TransferStatus.Draft, current.Request.Status);
        await ExpectAsync(depot, HttpMethod.Get, route, HttpStatusCode.NotFound);
        current = await ActAsync(section, "submit");
        Assert.Equal(TransferStatus.Pending, current.Request.Status);
        await ExpectAsync(otherSection, HttpMethod.Get, route, HttpStatusCode.NotFound);
        await ExpectAsync(section, HttpMethod.Post, route + "/decision", HttpStatusCode.Forbidden,
            new StockRequestCommand(current.Version, Lines: [new(a, 1)]));
        var assistantId = (await GetAsync<StaffProfile>(assistant, "/me")).Id;
        await ExpectAsync(owner, HttpMethod.Post, "/staff/delegations", HttpStatusCode.NoContent,
            new GrantDelegation(assistantId, TransferPermissions.Review, dept, DateTimeOffset.UtcNow.AddDays(1)));
        await ExpectAsync(assistant, HttpMethod.Post, route + "/decision", HttpStatusCode.Forbidden, new StockRequestCommand(current.Version));
        current = await ActAsync(assistant, "recommendations", "Onay önerilir");

        var rollback = await PostAsync(section, Path, opening with { Lines = [new(a, 1), new(b, secondSource.OnHand + 1)] });
        var rollbackRoute = Path + "/" + rollback.Request.Id;
        rollback = await PostAsync(section, rollbackRoute + "/submit", new StockRequestCommand(rollback.Version));
        await ExpectAsync(depot, HttpMethod.Post, rollbackRoute + "/decision", HttpStatusCode.Conflict,
            new StockRequestCommand(rollback.Version, Lines: [new(a, 1), new(b, secondSource.OnHand + 1)]));
        Assert.Equal((firstSource.OnHand, 0), await StockAsync(a, warehouse));
        Assert.Equal(TransferStatus.Pending, (await GetAsync<StockRequestDetail>(section, rollbackRoute)).Request.Status);
        var rejected = await PostAsync(depot, rollbackRoute + "/decision", new StockRequestCommand(rollback.Version,
            "Depoda bulunamadı", Lines: [new(a, 0), new(b, 0)]));
        Assert.Equal(TransferStatus.Rejected, rejected.Request.Status);

        await ExpectAsync(depot, HttpMethod.Post, route + "/decision", HttpStatusCode.BadRequest,
            new StockRequestCommand(current.Version, Lines: [new(a, 8), new(b, 4)]));
        current = await ActAsync(depot, "decision", "Kısmi onay", lines: [new(a, 8), new(b, 4)]);
        Assert.Equal(TransferStatus.PartlyApproved, current.Request.Status);
        Assert.Equal((firstSource.OnHand, 8), await StockAsync(a, warehouse));
        Assert.Equal((secondSource.OnHand, 4), await StockAsync(b, warehouse));
        var reservedViolation = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE sfi_v3."InventoryStocks" SET "Reserved"=0 WHERE "ProductId"={a} AND "LocationId"={warehouse}
            """));
        Assert.Equal("23514", reservedViolation.SqlState);
        current = await ActAsync(depot, "prepare");
        Assert.Equal(TransferStatus.Preparing, current.Request.Status);
        await ExpectAsync(depot, HttpMethod.Post, route + "/shipments", HttpStatusCode.Conflict,
            new StockRequestCommand(current.Version, Reference: "BAD-SHIP", Lines: [new(a, 1), new(b, 5)]));
        Assert.Equal((firstSource.OnHand, 8), await StockAsync(a, warehouse));
        var dispatchKey = Guid.NewGuid();
        var dispatch = new StockRequestCommand(current.Version, Reference: "S-001", Lines: [new(a, 4), new(b, 2)]);
        var recordedDispatch = await PostResultAsync(depot, route + "/shipments", dispatch, dispatchKey);
        current = await GetAsync<StockRequestDetail>(depot, route);
        Assert.Equal(TransferStatus.PartlyShipped, current.Request.Status);
        Assert.Equal(6, current.Request.Transit);
        var firstDispatch = Assert.Single(current.Batches).Id;
        await api.StopAsync();
        await api.RestartAsync();
        Assert.Equal(recordedDispatch, await PostResultAsync(depot, route + "/shipments", dispatch, dispatchKey));
        Assert.Equal(firstDispatch, Assert.Single((await GetAsync<StockRequestDetail>(depot, route)).Batches).Id);
        await ExpectAsync(depot, HttpMethod.Post, route + "/shipments", HttpStatusCode.Conflict,
            dispatch with { ExpectedVersion = current.Version }, Guid.NewGuid());
        current = await ActAsync(depot, "shipments", reference: "S-002", lines: [new(a, 2), new(b, 1)]);
        var secondDispatch = current.Batches.Single(x => x.Reference == "S-002").Id;
        current = await ActAsync(depot, "cancel", "Kalan sevk iptal edildi");
        Assert.Equal(TransferStatus.Shipped, current.Request.Status);
        Assert.All(current.Items, x => Assert.Equal(0, x.Reserved));
        Assert.Equal((firstSource.OnHand - 6, 0), await StockAsync(a, warehouse));
        Assert.Equal((secondSource.OnHand - 3, 0), await StockAsync(b, warehouse));
        Assert.Equal(firstDest, await StockAsync(a, dept));
        Assert.Equal(baseline, await db.Stocks.SumAsync(s => (long)s.OnHand) + current.Request.Transit);

        var receive = new StockRequestCommand(current.Version, Reference: "R-001", ShipmentId: firstDispatch, Lines: [new(a, 2), new(b, 1)]);
        var parallel = await Task.WhenAll(
            StatusAsync(section, HttpMethod.Post, route + "/receipts", receive, Guid.NewGuid()),
            StatusAsync(section2, HttpMethod.Post, route + "/receipts", receive, Guid.NewGuid()));
        Assert.Single(parallel, s => s == HttpStatusCode.OK);
        Assert.Single(parallel, s => s == HttpStatusCode.Conflict);
        current = await GetAsync<StockRequestDetail>(section, route);
        Assert.Equal(TransferStatus.PartlyReceived, current.Request.Status);
        Assert.Equal((firstDest.OnHand + 2, firstDest.Reserved), await StockAsync(a, dept));
        var unrelated = new StockRequestCommand(current.Version, Reference: "R-FOREIGN", ShipmentId: secondDispatch + 100_000, Lines: [new(a, 1)]);
        await ExpectAsync(section, HttpMethod.Post, route + "/receipts", HttpStatusCode.NotFound, unrelated);
        parallel = await Task.WhenAll(
            StatusAsync(section, HttpMethod.Post, route + "/receipts", new StockRequestCommand(current.Version,
                Reference: "R-002", ShipmentId: firstDispatch, Lines: [new(a, 2), new(b, 1)]), Guid.NewGuid()),
            StatusAsync(section2, HttpMethod.Post, route + "/receipts", new StockRequestCommand(current.Version,
                Reference: "R-003", ShipmentId: firstDispatch, Lines: [new(a, 2), new(b, 1)]), Guid.NewGuid()));
        Assert.Single(parallel, s => s == HttpStatusCode.OK);
        Assert.Single(parallel, s => s == HttpStatusCode.Conflict);
        current = await GetAsync<StockRequestDetail>(section, route);
        await ExpectAsync(section, HttpMethod.Post, route + "/receipts", HttpStatusCode.Conflict,
            new StockRequestCommand(current.Version, Reference: "R-OVER", ShipmentId: firstDispatch, Lines: [new(a, 1)]));
        current = await ActAsync(section, "receipts", reference: "R-004", batch: secondDispatch, lines: [new(a, 1)]);
        current = await ActAsync(section, "differences", "Eksik kutu", "D-001", secondDispatch, [new(a, 1), new(b, 1)]);
        Assert.Equal(2, current.Request.Transit);
        await ExpectAsync(section, HttpMethod.Post, route + "/write-offs", HttpStatusCode.Forbidden,
            new StockRequestCommand(current.Version, "Fark", "W-NO", secondDispatch, [new(b, 1)]));
        current = await ActAsync(owner, "returns", "Depoda teslim alındı", "RT-001", secondDispatch, [new(a, 1)]);
        current = await ActAsync(owner, "write-offs", "Belgeli taşıma kaybı", "W-001", secondDispatch, [new(b, 1)]);
        Assert.Equal(TransferStatus.Completed, current.Request.Status);
        Assert.Equal(0, current.Request.Transit);
        Assert.Equal((firstDest.OnHand + 5, firstDest.Reserved), await StockAsync(a, dept));
        Assert.Equal((secondDest.OnHand + 2, secondDest.Reserved), await StockAsync(b, dept));
        Assert.Equal((firstSource.OnHand - 5, 0), await StockAsync(a, warehouse));
        Assert.Equal(baseline - 1, await db.Stocks.SumAsync(s => (long)s.OnHand));
        Assert.Equal(1, current.Items.Sum(x => x.WrittenOff));
        Assert.Equal(1, current.Items.Sum(x => x.Returned));
        Assert.True(await db.Movements.CountAsync(m => m.Kind == StockMovementKind.TransferOut) == 4);
        Assert.NotEmpty((await GetAsync<PageResult<StockRequestRow>>(section, Path + "?mine=true&closed=true")).Items);
        Assert.Empty((await GetAsync<PageResult<StockRequestRow>>(section, Path + "?transit=true")).Items);
        var shippedReport = await GetAsync<ReportPage>(owner, "/reports/shipments");
        var deliveredReport = await GetAsync<ReportPage>(owner, "/reports/deliveries");
        Assert.Equal(-await db.Movements.Where(x => x.Kind == StockMovementKind.TransferOut).SumAsync(x => (long)x.Delta),
            shippedReport.Rows.Sum(x => x.Quantity));
        Assert.Equal(await db.Movements.Where(x => x.Kind == StockMovementKind.TransferIn).SumAsync(x => (long)x.Delta),
            deliveredReport.Rows.Sum(x => x.Quantity));

        var grant = (await GetAsync<DelegationRow[]>(owner, "/staff/delegations")).Single(x => x.UserId == assistantId);
        await ExpectAsync(owner, HttpMethod.Post, $"/staff/delegations/{grant.Id}/revocation", HttpStatusCode.NoContent);
        await ExpectAsync(assistant, HttpMethod.Get, route, HttpStatusCode.Forbidden);

        async Task<StockRequestDetail> ActAsync(HttpClient client, string operation, string? note = null,
            string? reference = null, int? batch = null, TransferQuantity[]? lines = null) =>
            await PostAsync(client, route + "/" + operation, new StockRequestCommand(current.Version, note, reference, batch, lines));

        async Task<(int OnHand, int Reserved)> StockAsync(int product, int location)
        {
            var value = await db.Stocks.AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == product && x.LocationId == location);
            return value is null ? (0, 0) : (value.OnHand, value.Reserved);
        }

        async Task<HttpClient> EmployeeAsync(int role, int site, string username)
        {
            await ExpectAsync(anon, HttpMethod.Post, "/auth/registrations", HttpStatusCode.Accepted,
                new RegisterEmployee("Test Personel", username, null, role, site, password, password));
            var pending = (await GetAsync<StaffRequest[]>(owner, "/staff/requests")).Single(x => x.Username == username);
            await ExpectAsync(owner, HttpMethod.Post, $"/staff/requests/{pending.Id}/decision", HttpStatusCode.NoContent,
                new DecideAccount(true, role, [site], null));
            var staff = api.CreateClient();
            await SignInAsync(staff, username, password, false);
            return staff;
        }
    }

    private static string ReadConnection(string variable, out string target)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(variable), true,
            out var value, out var database) && database!.StartsWith("sfi_v3_test_transfers_", StringComparison.Ordinal));
        target = database!;
        return value!;
    }

    private static async Task SignInAsync(HttpClient client, string username, string password, bool owner)
    {
        using var response = await client.PostAsJsonAsync(owner ? "/api/v1/auth/management/login" : "/api/v1/auth/personnel/login",
            new StaffLogin(username, password));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await response.Content.ReadFromJsonAsync<StaffSession>())!.AccessToken);
    }

    private static async Task<T> GetAsync<T>(HttpClient client, string path)
    {
        using var res = await client.GetAsync("/api/v1" + path);
        Assert.True(res.IsSuccessStatusCode, $"GET {path} returned {(int)res.StatusCode}.");
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task<StockRequestDetail> PostAsync(HttpClient client, string path, object dto, Guid? key = null)
    {
        var result = await PostResultAsync(client, path, dto, key);
        return await GetAsync<StockRequestDetail>(client, Path + "/" + result.Id);
    }

    private static async Task<StockRequestResult> PostResultAsync(HttpClient client, string path, object dto, Guid? key = null)
    {
        using var response = await SendAsync(client, HttpMethod.Post, path, dto, key ?? Guid.NewGuid());
        Assert.True(response.IsSuccessStatusCode, $"POST {path} returned {(int)response.StatusCode}.");
        return (await response.Content.ReadFromJsonAsync<StockRequestResult>())!;
    }

    private static async Task ExpectAsync(HttpClient client, HttpMethod method, string path, HttpStatusCode expected, object? dto = null, Guid? key = null) =>
        Assert.Equal(expected, await StatusAsync(client, method, path, dto, key ?? Guid.NewGuid()));

    private static async Task<HttpStatusCode> StatusAsync(HttpClient client, HttpMethod method, string path, object? dto, Guid key)
    {
        using var response = await SendAsync(client, method, path, dto, key);
        return response.StatusCode;
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? dto, Guid key)
    {
        using var request = new HttpRequestMessage(method, "/api/v1" + path);
        if (dto is not null) request.Content = JsonContent.Create(dto);
        request.Headers.Add("Idempotency-Key", key.ToString("D"));
        return await client.SendAsync(request);
    }

    private sealed class TransferFactAttribute : FactAttribute
    {
        public TransferFactAttribute()
        {
            if (new[] { OwnerVariable, RuntimeVariable }.Any(x => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(x))))
                Skip = "Dedicated isolated PostgreSQL transfer owner and runtime connections are required.";
        }
    }
}
