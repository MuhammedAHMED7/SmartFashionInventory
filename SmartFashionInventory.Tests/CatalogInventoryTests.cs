using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Drawing;
using System.Drawing.Imaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class CatalogInventoryTests
{
    private const string Variable = "SFI_V3_CATALOG_TEST_CONNECTION";
    private const string Api = "/api/v1";

    [CatalogPostgresFact]
    public async Task CatalogInventoryAndCorrectionsAreScopedAtomicAndIdempotent()
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(Variable), true,
            out var connection, out var target) && target!.StartsWith("sfi_v3_test_catalog_", StringComparison.Ordinal));
        var builder = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(builder, connection);
        await using var db = new InventoryDbContext(builder.Options);
        Assert.True(await db.Database.CanConnectAsync());
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));

        await using var api = await TestApi.StartAsync("Development", connection);
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using (var scope = api.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<StaffIdentity>().BootstrapAsync("Örnek Yönetici", "Catalog.Owner",
                secret, secret, default);
        }
        using var owner = api.CreateClient();
        await SignInAsync(owner, "Catalog.Owner", secret, true);
        using var anonymous = api.CreateClient();
        await ExpectedAsync(anonymous, HttpMethod.Get, "/catalog/variants", null, HttpStatusCode.Unauthorized);
        var options = await GetAsync<CatalogOptions>(owner, "/catalog/options");
        var department = options.Locations.First(s => s.Kind == 2).Id;
        var other = options.Locations.Last(s => s.Kind == 2).Id;
        var warehouse = options.Locations.Single(s => s.Kind == 1).Id;
        var staff = new Dictionary<int, HttpClient>();
        try
        {
            foreach (var role in Enumerable.Range(2, 6))
            {
                var site = role == 6 ? warehouse : department;
                var username = $"Catalog.Staff{role}";
                await ExpectedAsync(anonymous, HttpMethod.Post, "/auth/registrations",
                    new RegisterEmployee("Örnek Çalışan", username, null, role, site, secret, secret), HttpStatusCode.Accepted);
                var pending = (await GetAsync<StaffRequest[]>(owner, "/staff/requests")).Single(row => row.Username == username);
                await ExpectedAsync(owner, HttpMethod.Post, $"/staff/requests/{pending.Id}/decision",
                    new DecideAccount(true, role, [site], null), HttpStatusCode.NoContent);
                var staffClient = api.CreateClient();
                staff.Add(role, staffClient);
                await SignInAsync(staffClient, username, secret, false);
            }

            var assistant = staff[2];
            var section = staff[3];
            var seller = staff[4];
            await ExpectedAsync(assistant, HttpMethod.Get, "/catalog/variants", null, HttpStatusCode.Forbidden);
            foreach (var (role, client) in staff.Where(x => x.Key >= 3))
            {
                Assert.NotEmpty((await GetAsync<PageResult<CatalogProduct>>(client, "/catalog/variants")).Items);
                await ExpectedAsync(client, HttpMethod.Get, $"/inventory/{other}/balances", null, HttpStatusCode.Forbidden);
                var claimedSite = role == 6 ? warehouse : department;
                Assert.All((await GetAsync<PageResult<StockRow>>(client, "/inventory/balances")).Items,
                    row => Assert.Equal(claimedSite, row.LocationId));
            }

            var category = await SendAsync<CatalogChoice>(owner, HttpMethod.Post, "/catalog/lookups/category", new SaveCatalogChoice("Işıklı Giyim", true));
            var brand = await SendAsync<CatalogChoice>(owner, HttpMethod.Post, "/catalog/lookups/brand", new SaveCatalogChoice("Işık Tasarım", true));
            var size = await SendAsync<CatalogChoice>(owner, HttpMethod.Post, "/catalog/lookups/size", new SaveCatalogChoice("44", true));
            var color = await SendAsync<CatalogChoice>(owner, HttpMethod.Post, "/catalog/lookups/color", new SaveCatalogChoice("Gümüş", true));
            var alternate = await SendAsync<CatalogChoice>(owner, HttpMethod.Post, "/catalog/lookups/size", new SaveCatalogChoice("Standart", true));
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/lookups/brand", new SaveCatalogChoice("IŞIK TASARIM", true), HttpStatusCode.Conflict);

            var input = new SaveCatalogProduct("P4-MODEL", "P4-001", "Işıklı Gömlek", "2000000095101", category.Id, brand.Id,
                "Gömlek", size.Id, color.Id, "Örnek", 100_039, null);
            await ExpectedAsync(section, HttpMethod.Post, "/catalog/variants", input, HttpStatusCode.Forbidden);
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/variants", input with { SalePriceKurus = -1 }, HttpStatusCode.BadRequest);
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/variants", input with { SizeId = brand.Id }, HttpStatusCode.BadRequest);
            var product = await SendAsync<CatalogProduct>(owner, HttpMethod.Post, "/catalog/variants", input);
            var p = $"/catalog/variants/{product.Id}";
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/variants", input, HttpStatusCode.Conflict);
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/variants", input with { Sku = "P4-002", SizeId = alternate.Id }, HttpStatusCode.Conflict);
            await ExpectedAsync(owner, HttpMethod.Post, "/catalog/variants", input with { Sku = "P4-002", Barcode = null }, HttpStatusCode.Conflict);
            var second = await SendAsync<CatalogProduct>(owner, HttpMethod.Post, "/catalog/variants", input with
                { Sku = "P4-002", SizeId = alternate.Id, Barcode = null, SalePriceKurus = 100_999 });
            Assert.Equal(product.StyleCode, second.StyleCode);
            product = await SendAsync<CatalogProduct>(owner, HttpMethod.Put, p, input with { ExpectedVersion = product.Version, SalePriceKurus = 100_041 });
            Assert.Equal(100_041, product.SalePriceKurus);
            await ExpectedAsync(owner, HttpMethod.Put, p, input with { ExpectedVersion = unchecked(product.Version + 1234) }, HttpStatusCode.Conflict);
            var match = await GetAsync<PageResult<CatalogProduct>>(owner, $"/catalog/variants?q={Uri.EscapeDataString("ışıklı")}&brandId={brand.Id}&categoryId={category.Id}&sort=price&desc=true&pageSize=1");
            Assert.Equal(2, match.Total);
            Assert.Equal(second.Id, Assert.Single(match.Items).Id);
            var archived = await SendAsync<CatalogProduct>(owner, HttpMethod.Put, p + "/status", new SetCatalogStatus(false, product.Version));
            Assert.False(archived.Active);
            Assert.False((await GetAsync<CatalogProduct>(owner, p)).Active);
            product = await SendAsync<CatalogProduct>(owner, HttpMethod.Put, p + "/status", new SetCatalogStatus(true, archived.Version));
            Assert.True(product.Active);

            using var canvas = new Bitmap(128, 128, PixelFormat.Format32bppArgb);
            using (var paint = Graphics.FromImage(canvas)) paint.Clear(Color.Crimson);
            using var buffer = new MemoryStream();
            canvas.Save(buffer, ImageFormat.Png);
            var png = buffer.ToArray();
            await ExpectedAsync(owner, HttpMethod.Put, p + "/image", new ProductImagePayload([1, 2, 3]), HttpStatusCode.BadRequest);
            await ExpectedAsync(owner, HttpMethod.Put, p + "/image", new ProductImagePayload(new byte[1_048_577]), HttpStatusCode.BadRequest);
            await ExpectedAsync(seller, HttpMethod.Put, p + "/image", new ProductImagePayload(png), HttpStatusCode.Forbidden);
            await ExpectedAsync(owner, HttpMethod.Put, p + "/image", new ProductImagePayload(png), HttpStatusCode.NoContent);
            Assert.NotEmpty((await GetAsync<ProductImagePayload>(owner, p + "/image")).Png);
            await ExpectedAsync(seller, HttpMethod.Get, p, null, HttpStatusCode.NotFound);

            var newly = await GetAsync<StockRow>(owner, $"/inventory/{department}/balances/{product.Id}");
            Assert.Equal(0u, newly.Version);
            var created = await ProposeAsync(owner, newly, 20, Guid.NewGuid());
            Assert.Equal(0, (await GetAsync<StockRow>(owner, $"/inventory/{department}/balances/{product.Id}")).OnHand);
            var createKey = Guid.NewGuid();
            var approved = await DecideAsync(owner, created.Id, true, createKey);
            Assert.Equal(approved, await DecideAsync(owner, created.Id, true, createKey));
            await api.StopAsync();
            await api.RestartAsync();
            Assert.Equal(approved, await DecideAsync(owner, created.Id, true, createKey));
            Assert.Equal(20, approved.ResultOnHand);
            Assert.Equal(product.Id, (await GetAsync<CatalogProduct>(seller, p + $"?locationId={department}")).Id);
            await ExpectedAsync(seller, HttpMethod.Get, p + $"/image?locationId={other}", null, HttpStatusCode.Forbidden);
            Assert.NotEmpty((await GetAsync<ProductImagePayload>(seller, p + "/image")).Png);

            var productFilters = $"?productId={product.Id}&brandId={product.BrandId}&sizeId={product.SizeId}&colorId={product.ColorId}";
            Assert.Single((await GetAsync<PageResult<StockRow>>(section, "/inventory/balances" + productFilters)).Items);
            Assert.Single((await GetAsync<PageResult<StockMovementRow>>(section, "/inventory/movements" + productFilters)).Items);
            Assert.Single((await GetAsync<PageResult<StockAdjustmentRow>>(owner, "/inventory/adjustments" + productFilters)).Items);
            Assert.Empty((await GetAsync<PageResult<StockRow>>(section, $"/inventory/balances?productId={product.Id}&sizeId={second.SizeId}")).Items);

            var balancePath = $"/inventory/{department}/balances/{product.Id}";
            var stock = await GetAsync<StockRow>(section, balancePath);
            var threshold = await SendAsync<StockRow>(owner, HttpMethod.Put, balancePath + "/threshold", new SaveStockThreshold(25, stock.Version));
            Assert.True(threshold.LowStock);
            Assert.Contains((await GetAsync<PageResult<StockRow>>(section, $"/inventory/balances?low=true&productId={product.Id}")).Items, x => x.LowStock);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE sfi_v3."InventoryStocks" SET "Reserved"=8
                WHERE "ProductId"={product.Id} AND "LocationId"={department}
                """);
            stock = await GetAsync<StockRow>(section, balancePath);
            Assert.Equal(12, stock.Available);
            var invalid = new ProposeStockAdjustment(product.Id, department, -13, "Sayım", null, null, stock.Version);
            await ExpectedAsync(section, HttpMethod.Post, "/inventory/adjustments", invalid, HttpStatusCode.BadRequest, Guid.NewGuid());
            await ExpectedAsync(section, HttpMethod.Post, "/inventory/adjustments", invalid with { Delta = -30 }, HttpStatusCode.BadRequest, Guid.NewGuid());
            await ExpectedAsync(seller, HttpMethod.Post, "/inventory/adjustments", invalid with { Delta = 1 }, HttpStatusCode.Forbidden, Guid.NewGuid());

            var retry = Guid.NewGuid();
            var first = await ProposeAsync(section, stock, 3, retry);
            Assert.Equal(first.Id, (await ProposeAsync(section, stock, 3, retry)).Id);
            await ExpectedAsync(section, HttpMethod.Post, "/inventory/adjustments", invalid with { Delta = 4 }, HttpStatusCode.Conflict, retry);
            var competing = await ProposeAsync(section, stock, 7, Guid.NewGuid());
            using var owner2 = api.CreateClient();
            await SignInAsync(owner2, "Catalog.Owner", secret, true);
            var jobs = await Task.WhenAll(
                HttpAsync(owner, HttpMethod.Post, $"/inventory/adjustments/{first.Id}/decision", new DecideStockAdjustment(true, "Uygun"), Guid.NewGuid()),
                HttpAsync(owner2, HttpMethod.Post, $"/inventory/adjustments/{competing.Id}/decision", new DecideStockAdjustment(true, "Uygun"), Guid.NewGuid()));
            try
            {
                Assert.Single(jobs, j => j.IsSuccessStatusCode);
                Assert.Single(jobs, j => j.StatusCode == HttpStatusCode.Conflict);
            }
            finally { foreach (var job in jobs) job.Dispose(); }

            stock = await GetAsync<StockRow>(owner, balancePath);
            Assert.Contains(stock.OnHand, new[] { 23, 27 });
            var late = await ProposeAsync(section, stock, 10, Guid.NewGuid());
            var movementsBefore = await db.Movements.CountAsync();
            await ExpectedAsync(owner, HttpMethod.Post, $"/inventory/adjustments/{late.Id}/decision",
                new DecideStockAdjustment(true, "Uygun"), HttpStatusCode.Conflict, createKey);
            Assert.Equal(movementsBefore, await db.Movements.CountAsync());
            Assert.Equal(stock.OnHand, (await GetAsync<StockRow>(owner, balancePath)).OnHand);
            var last = Assert.Single((await GetAsync<PageResult<StockMovementRow>>(owner,
                $"/inventory/movements?productId={product.Id}")).Items, m => m.Before == 20);
            var reversal = await ProposeAsync(section, stock, -last.Delta, Guid.NewGuid(), last.Id);
            var corrected = await DecideAsync(owner, reversal.Id, true, Guid.NewGuid());
            Assert.Equal(20, corrected.ResultOnHand);
            Assert.Equal(last.Id, (await GetAsync<PageResult<StockMovementRow>>(owner, $"/inventory/movements?productId={product.Id}"))
                .Items.Single(m => m.Id == corrected.MovementId).OriginalMovementId);
            Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE sfi_v3."StockMovements" SET "Before"="Before" WHERE "Id"={last.Id}"""))).SqlState);
            Assert.Equal("23514", (await Assert.ThrowsAsync<PostgresException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE sfi_v3."InventoryStocks" SET "OnHand"="OnHand"+1 WHERE "ProductId"={product.Id} AND "LocationId"={department}"""))).SqlState);

            var helper = await GetAsync<StaffProfile>(assistant, "/me");
            await ExpectedAsync(owner, HttpMethod.Post, "/staff/delegations",
                new GrantDelegation(helper.Id, InventoryPermissions.InventoryRead, department, DateTimeOffset.UtcNow.AddDays(1)), HttpStatusCode.NoContent);
            Assert.NotEmpty((await GetAsync<PageResult<StockRow>>(assistant, "/inventory/balances")).Items);
            await ExpectedAsync(assistant, HttpMethod.Get, $"/inventory/{other}/balances", null, HttpStatusCode.Forbidden);
            var grant = (await GetAsync<DelegationRow[]>(owner, "/staff/delegations")).Single(d => d.UserId == helper.Id);
            await ExpectedAsync(owner, HttpMethod.Post, $"/staff/delegations/{grant.Id}/revocation", null, HttpStatusCode.NoContent);
            await ExpectedAsync(assistant, HttpMethod.Get, "/inventory/balances", null, HttpStatusCode.Forbidden);
            var supervisor = await GetAsync<StaffProfile>(section, "/me");
            var beforeSuspension = await GetAsync<StockRow>(owner, balancePath);
            var race = await Task.WhenAll(
                HttpAsync(owner, HttpMethod.Put, $"/staff/employees/{supervisor.Id}/suspension", new SetEmployeeSuspension(true), null),
                HttpAsync(section, HttpMethod.Post, "/inventory/adjustments",
                    new ProposeStockAdjustment(product.Id, department, 1, "Sayım", null, null, beforeSuspension.Version), Guid.NewGuid()));
            try
            {
                Assert.Equal(HttpStatusCode.NoContent, race[0].StatusCode);
                if (race[1].IsSuccessStatusCode)
                    Assert.Equal("Pending", (await race[1].Content.ReadFromJsonAsync<StockAdjustmentRow>())!.Status);
                else
                    Assert.Equal(HttpStatusCode.Unauthorized, race[1].StatusCode);
            }
            finally { foreach (var response in race) response.Dispose(); }
            await ExpectedAsync(section, HttpMethod.Get, "/inventory/balances", null, HttpStatusCode.Unauthorized);
            Assert.Equal(beforeSuspension.OnHand, (await GetAsync<StockRow>(owner, balancePath)).OnHand);

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO sfi_v3."Products" ("Sku","Name","Brand","Size","Color","CategoryId","PurchasePriceKurus","SalePriceKurus",
                  "IsActive","StyleCode","NameKey","ProductType","CreatedAt","BrandOptionId","SizeOptionId","ColorOptionId")
                SELECT 'PERF-' || n, 'Ölçüm ' || n, 'Işık', '44', 'Gümüş', {category.Id}, 100, (n*100), true,
                  'PERF-' || n, 'ÖLÇÜM ' || n, 'Gömlek', now(), {brand.Id}, {size.Id}, {color.Id}
                FROM generate_series(1, 3500) n
                """);
            var address = $"/catalog/variants?q={Uri.EscapeDataString("ölçüm")}&categoryId={category.Id}&brandId={brand.Id}&sizeId={size.Id}&colorId={color.Id}&sort=price&desc=true&page=20&pageSize=25";
            _ = await GetAsync<PageResult<CatalogProduct>>(owner, address);
            var timings = new List<double>();
            for (var i = 0; i < 12; i++)
            {
                var start = Stopwatch.GetTimestamp();
                var results = await GetAsync<PageResult<CatalogProduct>>(owner, address);
                timings.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                Assert.Equal(3500, results.Total);
                Assert.Equal(25, results.Items.Length);
                Assert.Equal(302_500, results.Items[0].SalePriceKurus);
            }
            timings.Sort();
            Console.WriteLine($"Phase04Perf rows=3500 samples=12 p50_ms={timings[5]:F2} p95_ms={timings[11]:F2} page_size=25");
        }
        finally { foreach (var client in staff.Values) client.Dispose(); }
    }

    private static Task<StockAdjustmentRow> ProposeAsync(HttpClient http, StockRow stock, int delta, Guid key, int? original = null) =>
        SendAsync<StockAdjustmentRow>(http, HttpMethod.Post, "/inventory/adjustments",
            new ProposeStockAdjustment(stock.ProductId, stock.LocationId, delta, "Sayım", null, original, stock.Version), key);

    private static Task<StockAdjustmentRow> DecideAsync(HttpClient http, int id, bool approve, Guid key) =>
        SendAsync<StockAdjustmentRow>(http, HttpMethod.Post, $"/inventory/adjustments/{id}/decision", new DecideStockAdjustment(approve, "Uygun"), key);

    private static async Task SignInAsync(HttpClient http, string username, string password, bool manager)
    {
        var session = await SendAsync<StaffSession>(http, HttpMethod.Post,
            manager ? "/auth/management/login" : "/auth/personnel/login", new StaffLogin(username, password));
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
    }

    private static Task<T> GetAsync<T>(HttpClient http, string uri) => SendAsync<T>(http, HttpMethod.Get, uri, null);

    private static async Task<T> SendAsync<T>(HttpClient http, HttpMethod method, string route, object? payload, Guid? key = null)
    {
        using var response = await HttpAsync(http, method, route, payload, key);
        Assert.True(response.IsSuccessStatusCode, $"{method} {route}: {(int)response.StatusCode}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task ExpectedAsync(HttpClient http, HttpMethod method, string route, object? payload, HttpStatusCode expected, Guid? key = null)
    {
        using var response = await HttpAsync(http, method, route, payload, key);
        Assert.True(response.StatusCode == expected, $"{method} {route}: expected {(int)expected}, got {(int)response.StatusCode}");
    }

    private static async Task<HttpResponseMessage> HttpAsync(HttpClient http, HttpMethod method, string route, object? payload, Guid? key)
    {
        using var request = new HttpRequestMessage(method, Api + route);
        if (payload is not null) request.Content = JsonContent.Create(payload);
        if (key is Guid token) request.Headers.Add("Idempotency-Key", token.ToString("D"));
        return await http.SendAsync(request);
    }

    private sealed class CatalogPostgresFactAttribute : FactAttribute
    {
        public CatalogPostgresFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable))) Skip = "A dedicated PostgreSQL catalog fixture is required.";
        }
    }
}
