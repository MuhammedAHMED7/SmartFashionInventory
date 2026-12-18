using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class Phase11VerificationTests
{
    private const string OwnerConnection = "SFI_V3_PERFORMANCE_TEST_CONNECTION";
    private const string RuntimeConnection = "SFI_V3_PERFORMANCE_RUNTIME_CONNECTION";

    [FixtureFact]
    [Trait("Phase", "11")]
    [Trait("Area", "Performance")]
    [Trait("Case", "V3-T27")]
    public async Task MeasuresRealHttpsAndPostgresAtTwoCatalogSizes()
    {
        var owner = Connection(OwnerConnection, "sfi_verify_owner");
        var runtime = Connection(RuntimeConnection, "sfi_v3_runtime");
        Assert.Equal(owner.Database, runtime.Database);
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, owner.ConnectionString);
        await using var db = new InventoryDbContext(options.Options);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await db.Database.MigrateAsync();
        Assert.True(await DevelopmentDatabase.SeedAsync(db));
        await db.Database.ExecuteSqlRawAsync("""
            GRANT USAGE ON SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT SELECT ON ALL TABLES IN SCHEMA sfi_v3 TO sfi_v3_runtime;
            GRANT INSERT, UPDATE ON sfi_v3."StaffSessions",sfi_v3."StaffSessionRefreshes" TO sfi_v3_runtime;
            GRANT UPDATE ON sfi_v3."Users" TO sfi_v3_runtime;
            GRANT INSERT ON sfi_v3."AuditLogs" TO sfi_v3_runtime;
            GRANT USAGE ON SEQUENCE sfi_v3."AuditLogs_Id_seq" TO sfi_v3_runtime;
            """);
        await using (var connection = new NpgsqlConnection(runtime.ConnectionString))
        {
            await connection.OpenAsync();
            await using var permissions = new NpgsqlCommand("""
                SELECT NOT (rolsuper OR rolcreatedb OR rolcreaterole OR rolreplication OR rolbypassrls)
                    AND NOT has_schema_privilege(current_user,'sfi_v3','CREATE')
                    AND NOT has_table_privilege(current_user,'sfi_v3."StockMovements"','UPDATE')
                    AND NOT has_table_privilege(current_user,'sfi_v3."StockMovements"','DELETE')
                FROM pg_roles WHERE rolname=current_user
                """, connection);
            Assert.Equal(true, await permissions.ExecuteScalarAsync());
        }

        var location = await db.Set<InventoryLocation>().Where(l => l.Kind == LocationKind.Department).OrderBy(l => l.Id).FirstAsync();
        var first = await db.Stocks.Select(x => x.Product).OrderBy(p => p.Id).FirstAsync();
        var photo = new ProductImage { ProductId = first.Id };
        photo.Replace(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aV1sAAAAASUVORK5CYII="));
        db.Add(photo);
        await db.SaveChangesAsync();

        var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        using var process = Process.GetCurrentProcess();
        var cpuBefore = process.TotalProcessorTime;
        var start = Stopwatch.GetTimestamp();
        await using var api = await TestApi.StartAsync("Development", runtime.ConnectionString,
            settings: ["--Logging:LogLevel:Default=Warning", "--Notifications:WorkerEnabled=false"]);
        Measure("API startup", 36, 1, [Stopwatch.GetElapsedTime(start).TotalMilliseconds]);
        using (var scope = api.Services.CreateScope())
        {
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            var unknownPassword = scope.ServiceProvider.GetRequiredService<UnknownStaffPassword>();
            await new StaffIdentity(db, passwordHasher, unknownPassword, TimeProvider.System)
                .BootstrapAsync("Yük Deneme Yönetici", "Perf.Owner", password, password, default);
            db.ChangeTracker.Clear();
        }
        using (var untrusted = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }))
            await Assert.ThrowsAsync<HttpRequestException>(() => untrusted.GetAsync(new Uri(api.HttpsAddress, "/health/live")));

        foreach (var size in new[] { 36, 1200 })
        {
            if (size > 36)
            {
                var now = DateTimeOffset.UtcNow;
                db.Attach(location);
                foreach (var batch in Enumerable.Range(37, size - 36).Chunk(100))
                {
                    foreach (var index in batch)
                    {
                        var product = new Product
                        {
                            Sku = $"PERF-{index:0000}", Name = $"Deneme Gömlek {index}", NameKey = $"DENEME GÖMLEK {index}",
                            Brand = first.Brand, StyleCode = $"PERF-{index:0000}", CategoryId = first.CategoryId,
                            Size = first.Size, Color = first.Color, ProductType = first.ProductType, BrandOptionId = first.BrandOptionId,
                            SizeOptionId = first.SizeOptionId, ColorOptionId = first.ColorOptionId, SalePriceKurus = 12345
                        };
                        var stock = new InventoryStock(product, location, 12, 2);
                        db.Add(new StockMovement(stock, $"PERF-OPEN-{index:0000}", now));
                    }
                    await db.SaveChangesAsync();
                    db.ChangeTracker.Clear();
                    db.Attach(location);
                }
                await db.Database.ExecuteSqlRawAsync("""ANALYZE sfi_v3."Products"; ANALYZE sfi_v3."InventoryStocks";""");
            }
            Assert.Equal(size, await db.Products.CountAsync());
            var clients = Enumerable.Range(0, 4).Select(_ => api.CreateClient()).ToArray();
            try
            {
                var logins = new double[clients.Length];
                for (var index = 0; index < clients.Length; index++)
                {
                    var at = Stopwatch.GetTimestamp();
                    using var login = await clients[index].PostAsJsonAsync("/api/v1/auth/management/login", new StaffLogin("Perf.Owner", password));
                    login.EnsureSuccessStatusCode();
                    var session = Assert.IsType<StaffSession>(await login.Content.ReadFromJsonAsync<StaffSession>());
                    clients[index].DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
                    logins[index] = Stopwatch.GetElapsedTime(at).TotalMilliseconds;
                }
                Measure("Management login", size, 1, logins);
                var term = size > 36 ? "PERF-" : Uri.EscapeDataString(first.Sku);
                var queries = new (string Name, string Path)[]
                {
                    ("Product search", $"/api/v1/catalog/variants?q={term}&pageSize=25"),
                    ("Scoped catalog filter", $"/api/v1/catalog/variants?locationId={location.Id}&categoryId={first.CategoryId}&active=true&pageSize=25"),
                    ("Image request", $"/api/v1/catalog/variants/{first.Id}/image"),
                    ("Inventory grid data", $"/api/v1/inventory/balances?locationId={location.Id}&pageSize=25"),
                    ("Manager dashboard", "/api/v1/reports/dashboard"),
                    ("Stock report", $"/api/v1/reports/stock?locationId={location.Id}"),
                    ("CSV export", $"/api/v1/reports/stock/export?format=csv&locationId={location.Id}"),
                    ("Excel export", $"/api/v1/reports/stock/export?format=xlsx&locationId={location.Id}"),
                    ("Notification list", "/api/v1/notifications")
                };
                foreach (var query in queries)
                {
                    await ReadAsync(clients[0], query.Path);
                    var samples = new List<double>(24);
                    for (var iteration = 0; iteration < 6; iteration++)
                        samples.AddRange(await Task.WhenAll(clients.Select(client => ReadAsync(client, query.Path))));
                    Measure(query.Name, size, clients.Length, samples);
                }
                var expectedStocks = await db.Stocks.CountAsync(row => row.LocationId == location.Id);
                var request = new RetailQuestion(null, "stock", location.Id, null, null);
                await ReadRetailAsync(clients[0], request, expectedStocks);
                var retailSamples = new List<double>(8);
                for (var iteration = 0; iteration < 2; iteration++)
                    retailSamples.AddRange(await Task.WhenAll(clients.Select(client => ReadRetailAsync(client, request, expectedStocks))));
                Measure("Retail assistant stock report", size, clients.Length, retailSamples);

                var stock = await clients[0].GetFromJsonAsync<ReportPage>($"/api/v1/reports/stock?locationId={location.Id}");
                Assert.Equal(await db.Stocks.CountAsync(row => row.LocationId == location.Id), stock!.Total);
                Assert.Equal(Math.Min(50, stock.Total), stock.Rows.Length);
                var page = await clients[0].GetFromJsonAsync<PageResult<CatalogProduct>>(
                    $"/api/v1/catalog/variants?locationId={location.Id}&pageSize=25");
                Assert.Equal(Math.Min(25, page!.Total), page.Items.Length);
                Assert.All(page.Items, item => Assert.NotNull(item.AvailableAtLocation));
                using var wrongFormat = await clients[0].GetAsync("/api/v1/reports/stock/export?format=unknown");
                Assert.Equal(HttpStatusCode.BadRequest, wrongFormat.StatusCode);
            }
            finally { foreach (var client in clients) client.Dispose(); }
        }
        process.Refresh();
        Console.WriteLine(JsonSerializer.Serialize(new { Metric = "process", CpuMilliseconds = (process.TotalProcessorTime - cpuBefore).TotalMilliseconds,
            WorkingMiB = Math.Round(process.WorkingSet64 / 1048576d, 1), PeakMiB = Math.Round(process.PeakWorkingSet64 / 1048576d, 1) }));
    }

    private static async Task<double> ReadRetailAsync(HttpClient client, RetailQuestion request, int expectedStocks)
    {
        var start = Stopwatch.GetTimestamp();
        using var response = await client.PostAsJsonAsync("/api/v1/assistant/retail/report", request);
        response.EnsureSuccessStatusCode();
        var result = Assert.IsType<RetailAnswer>(await response.Content.ReadFromJsonAsync<RetailAnswer>());
        Assert.Equal("local", result.Mode);
        Assert.Equal(expectedStocks, result.Table!.Total);
        Assert.Equal(Math.Min(25, expectedStocks), result.Table.Rows.Length);
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private static async Task<double> ReadAsync(HttpClient client, string path)
    {
        var start = Stopwatch.GetTimestamp();
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        Assert.NotEmpty(await response.Content.ReadAsByteArrayAsync());
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    internal static void Measure(string metric, int skus, int clients, IReadOnlyCollection<double> samples)
    {
        var sorted = samples.OrderBy(value => value).ToArray();
        double Percentile(double fraction) => Math.Round(sorted[(int)Math.Ceiling(sorted.Length * fraction) - 1], 2);
        Console.WriteLine(JsonSerializer.Serialize(new { Metric = metric, Skus = skus, Clients = clients, Samples = sorted.Length,
            P50 = Percentile(.5), P95 = Percentile(.95), Errors = 0 }));
    }

    private static NpgsqlConnectionStringBuilder Connection(string variable, string role)
    {
        Assert.True(InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(variable), true, out var value, out var name)
            && name!.StartsWith("sfi_v3_test_performance_", StringComparison.Ordinal));
        var settings = new NpgsqlConnectionStringBuilder(value);
        Assert.Equal(role, settings.Username);
        return settings;
    }

    private sealed class FixtureFactAttribute : FactAttribute
    {
        public FixtureFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(OwnerConnection)) ||
                string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(RuntimeConnection)))
                Skip = "An isolated PostgreSQL performance fixture is required.";
        }
    }
}
