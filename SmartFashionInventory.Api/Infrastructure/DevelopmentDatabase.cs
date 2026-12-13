using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Application;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public static class DevelopmentDatabase
{
    public static async Task<bool> SeedAsync(InventoryDbContext database, CancellationToken cancellationToken = default)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        await database.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(2751482, 1)", cancellationToken);

        if (await database.AuditLogs.AnyAsync(log => log.Action == "development-inventory-seeded" &&
                log.Reference == DemoInventory.Reference, cancellationToken))
        {
            return false;
        }

        if (await database.Set<Category>().AnyAsync(cancellationToken) ||
            await database.Set<Department>().AnyAsync(cancellationToken) ||
            await database.Set<InventoryLocation>().AnyAsync(cancellationToken) ||
            await database.Products.AnyAsync(cancellationToken))
        {
            throw new InvalidOperationException("The demo seed requires an empty catalog and no inventory locations.");
        }

        var demo = DemoInventory.Create();
        database.Stocks.AddRange(demo.Stocks);
        database.Movements.AddRange(demo.Movements);
        database.AuditLogs.Add(demo.AuditEntry);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2 || args[1] is not ("migrate" or "seed") ||
            !string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development",
                StringComparison.OrdinalIgnoreCase) ||
            !InventoryDatabaseOptions.TryValidate(Environment.GetEnvironmentVariable(InventoryDatabaseOptions.AdminVariable),
                localOnly: true, out var connectionString, out var target))
        {
            Console.Error.WriteLine("Use Development and an explicit local sfi_v3_dev_* or sfi_v3_test_* PostgreSQL target.");
            return 2;
        }

        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options, connectionString);
        try
        {
            await using var database = new InventoryDbContext(options.Options);
            // Check connectivity first. Never let Migrate create a database on the caller's behalf.
            if (!await database.Database.CanConnectAsync())
            {
                Console.Error.WriteLine("The designated local development database is unavailable.");
                return 1;
            }

            Console.WriteLine($"Development target {target}");
            if (args[1] == "migrate")
            {
                await database.Database.MigrateAsync();
                Console.WriteLine("V3 migrations applied.");
            }
            else
            {
                if ((await database.Database.GetPendingMigrationsAsync()).Any())
                {
                    Console.Error.WriteLine("Apply the V3 migrations before seeding development data.");
                    return 1;
                }

                var created = await SeedAsync(database);
                Console.WriteLine(created ? "Synthetic inventory created." : "Synthetic inventory was already applied.");
            }

            return 0;
        }
        catch
        {
            Console.Error.WriteLine("The V3 development database operation failed. Check the target, permissions and schema.");
            return 1;
        }
    }
}
