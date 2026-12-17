using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Core.Domain;
using SmartFashionInventory.Services;
using Xunit;

namespace SmartFashionInventory.Tests;

public sealed class PostgresTests
{
    [PostgresFact]
    public async Task MigratesSeedsAndEnforcesConstraintsAndConcurrencyOnPostgres()
    {
        var requested = Environment.GetEnvironmentVariable(InventoryDatabaseOptions.TestVariable);
        if (!InventoryDatabaseOptions.TryValidate(requested, localOnly: true, out var connectionString, out var target) ||
            !target!.StartsWith("sfi_v3_test_", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Specify a dedicated empty local sfi_v3_test_* database.");
        }

        // Do not include the connection string or server exception text in test output.
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, connectionString);
        await using var database = new InventoryDbContext(options.Options);
        Assert.True(await database.Database.CanConnectAsync(), "The isolated PostgreSQL test database is unavailable.");
        Assert.Empty(await database.Database.GetAppliedMigrationsAsync());
        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await using var check = new NpgsqlCommand("""
                SELECT count(*) FROM information_schema.tables
                WHERE table_schema IN ('sfi_v3', 'public') AND table_type = 'BASE TABLE'
                """, connection);
            Assert.Equal(0L, (long)(await check.ExecuteScalarAsync())!);
        }

        await using var api = await TestApi.StartAsync("Production", connectionString);
        using var http = api.CreateClient();
        var client = new DesktopApiClient(http);
        Assert.Equal(ServerConnectionStatus.ServerNotReady, await client.CheckAsync());
        Assert.Empty(await database.Database.GetAppliedMigrationsAsync());
        await database.Database.MigrateAsync();
        await database.Database.MigrateAsync();
        Assert.Equal(database.Database.GetMigrations(), await database.Database.GetAppliedMigrationsAsync());
        Assert.Equal(ServerConnectionStatus.Ready, await client.CheckAsync());

        await using var otherDatabase = new InventoryDbContext(options.Options);
        var seeded = await Task.WhenAll(DevelopmentDatabase.SeedAsync(database), DevelopmentDatabase.SeedAsync(otherDatabase));
        Assert.Single(seeded, value => value);
        Assert.Equal(36, await database.Products.CountAsync());
        Assert.Equal(72, await database.Stocks.CountAsync());
        Assert.Equal(72, await database.Movements.CountAsync());
        Assert.Equal(1, await database.AuditLogs.CountAsync());
        Assert.Equal(7, await database.Set<RoleDefinition>().CountAsync());
        Assert.Equal(0, await database.Set<User>().CountAsync());
        Assert.Equal(0, await database.Movements.CountAsync(m => m.After != m.Stock.OnHand || m.Delta != m.Stock.OnHand));

        await using var sql = new NpgsqlConnection(connectionString);
        await sql.OpenAsync();
        await AssertConstraintAsync(sql, PostgresErrorCodes.UniqueViolation, """
            INSERT INTO sfi_v3."InventoryStocks" ("ProductId", "LocationId", "OnHand", "Reserved", "LowStockThreshold")
            SELECT "ProductId", "LocationId", "OnHand", "Reserved", "LowStockThreshold" FROM sfi_v3."InventoryStocks" LIMIT 1
            """);
        await AssertConstraintAsync(sql, PostgresErrorCodes.UniqueViolation, """
            INSERT INTO sfi_v3."Products" ("Sku", "Name", "Brand", "Size", "Color", "CategoryId",
                "PurchasePriceKurus", "SalePriceKurus", "IsActive")
            SELECT "Sku", "Name", "Brand", "Size", "Color", "CategoryId",
                "PurchasePriceKurus", "SalePriceKurus", "IsActive" FROM sfi_v3."Products" LIMIT 1
            """);
        await AssertConstraintAsync(sql, PostgresErrorCodes.ForeignKeyViolation, """
            INSERT INTO sfi_v3."InventoryStocks" ("ProductId", "LocationId", "OnHand", "Reserved", "LowStockThreshold")
            SELECT "ProductId", -1, 0, 0, 0 FROM sfi_v3."InventoryStocks" LIMIT 1
            """);
        await AssertConstraintAsync(sql, PostgresErrorCodes.CheckViolation,
            """ UPDATE sfi_v3."InventoryStocks" SET "OnHand" = -1 """);
        await AssertConstraintAsync(sql, PostgresErrorCodes.CheckViolation,
            """ UPDATE sfi_v3."InventoryStocks" SET "Reserved" = "OnHand" + 1 """);
        await AssertConstraintAsync(sql, PostgresErrorCodes.UniqueViolation, """
            INSERT INTO sfi_v3."StockMovements" ("ProductId", "LocationId", "Reference", "Kind", "Before", "Delta", "After", "OccurredAt")
            SELECT "ProductId", "LocationId", "Reference", "Kind", "Before", "Delta", "After", "OccurredAt"
            FROM sfi_v3."StockMovements" LIMIT 1
            """);

        var managerOne = InsertUserAsync(sql, "ManagerFixtureA", StoreRoles.PrimaryManager);
        await using var competingConnection = new NpgsqlConnection(connectionString);
        await competingConnection.OpenAsync();
        var managerTwo = InsertUserAsync(competingConnection, "ManagerFixtureB", StoreRoles.PrimaryManager);
        var attempts = await Task.WhenAll(managerOne, managerTwo);
        Assert.Single(attempts, state => state is null);
        Assert.Single(attempts, state => state == PostgresErrorCodes.UniqueViolation);
        Assert.Null(await InsertUserAsync(sql, "SellerFixtureA", 4));
        Assert.Null(await InsertUserAsync(sql, "SellerFixtureB", 4));
        await AssertConstraintAsync(sql, PostgresErrorCodes.CheckViolation, """
            INSERT INTO sfi_v3."EmployeeRequests" ("ApplicantUserId", "RequestedRoleId", "Status", "RequestedAt")
            SELECT "Id", 1, 0, now() FROM sfi_v3."Users" WHERE "RoleId" = 4 LIMIT 1
            """);

        database.ChangeTracker.Clear();
        otherDatabase.ChangeTracker.Clear();
        var stock = await database.Stocks.OrderBy(s => s.ProductId).ThenBy(s => s.LocationId).FirstAsync();
        var stale = await otherDatabase.Stocks.SingleAsync(s => s.ProductId == stock.ProductId && s.LocationId == stock.LocationId);
        database.Entry(stock).Property(nameof(InventoryStock.LowStockThreshold)).CurrentValue = 10;
        await database.SaveChangesAsync();
        otherDatabase.Entry(stale).Property(nameof(InventoryStock.LowStockThreshold)).CurrentValue = 12;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => otherDatabase.SaveChangesAsync());
    }

    private static async Task AssertConstraintAsync(NpgsqlConnection connection, string expectedState, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        var error = await Assert.ThrowsAsync<PostgresException>(() => command.ExecuteNonQueryAsync());
        Assert.Equal(expectedState, error.SqlState);
    }

    private static async Task<string?> InsertUserAsync(NpgsqlConnection connection, string name, int roleId)
    {
        const string insert = """
            INSERT INTO sfi_v3."Users" ("DisplayName", "Username", "NormalizedUsername", "PasswordHash",
                "Status", "RoleId", "SecurityStamp", "CreatedAt", "FailedSignIns")
            VALUES (@name, @name, upper(@name), @hash, 1, @role, gen_random_uuid(), now(), 0)
            """;
        var query = roleId == StoreRoles.PrimaryManager
            ? $""" WITH manager AS ({insert} RETURNING "Id") INSERT INTO sfi_v3."StoreAuthority" ("Id","ManagerUserId") SELECT 1,"Id" FROM manager """
            : insert;
        await using var command = new NpgsqlCommand(query, connection);
        var hash = new PasswordHasher<string>().HashPassword(name, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("hash", hash);
        command.Parameters.AddWithValue("role", roleId);
        try
        {
            await command.ExecuteNonQueryAsync();
            return null;
        }
        catch (PostgresException error)
        {
            return error.SqlState;
        }
    }
}

internal sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(InventoryDatabaseOptions.TestVariable)))
        {
            Skip = "An isolated local PostgreSQL test database is required.";
        }
    }
}
