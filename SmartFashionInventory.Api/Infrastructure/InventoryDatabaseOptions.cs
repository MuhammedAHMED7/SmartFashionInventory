using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace SmartFashionInventory.Api.Infrastructure;

public static class InventoryDatabaseOptions
{
    public const string ConnectionName = "InventoryV3";
    public const string AdminVariable = "SFI_V3_ADMIN_CONNECTION";
    public const string TestVariable = "SFI_V3_TEST_CONNECTION";

    public static bool TryValidate(string? value, bool localOnly, out string? connectionString, out string? database)
    {
        connectionString = null;
        database = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            var settings = new NpgsqlConnectionStringBuilder(value);
            var host = settings.Host;
            var target = settings.Database;
            if (string.IsNullOrWhiteSpace(host) || host.Contains(',') ||
                host.StartsWith('/') || host.StartsWith('@') ||
                target is null || target.Length is < 8 or > 63 || !target.StartsWith("sfi_v3_", StringComparison.Ordinal) ||
                target.Any(character => character is not (>= 'a' and <= 'z' or >= '0' and <= '9' or '_')) ||
                string.IsNullOrWhiteSpace(settings.Username))
            {
                return false;
            }

            var loopback = host == "127.0.0.1" || host == "::1";
            if (loopback)
            {
                if (localOnly && !target.StartsWith("sfi_v3_dev_", StringComparison.Ordinal) &&
                    !target.StartsWith("sfi_v3_test_", StringComparison.Ordinal))
                {
                    return false;
                }
            }
            else if (localOnly || settings.SslMode != SslMode.VerifyFull)
            {
                return false;
            }

            settings.PersistSecurityInfo = false;
            settings.IncludeErrorDetail = false;
            settings.LogParameters = false;
            settings.GssEncryptionMode = GssEncryptionMode.Disable;
            connectionString = settings.ConnectionString;
            database = target;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException)
        {
            return false;
        }
    }

    public static void Configure(DbContextOptionsBuilder builder, string? connectionString = null)
    {
        builder.UseNpgsql(options => options.MigrationsHistoryTable("__EFMigrationsHistory", InventoryDbContext.Schema));
        if (connectionString is not null)
        {
            builder.UseNpgsql(connectionString, options =>
                options.MigrationsHistoryTable("__EFMigrationsHistory", InventoryDbContext.Schema));
        }
    }
}

public sealed class DesignTimeInventoryDbContextFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args)
    {
        // Migration scaffolding and SQL generation deliberately have no connection.
        var options = new DbContextOptionsBuilder<InventoryDbContext>();
        InventoryDatabaseOptions.Configure(options);
        return new InventoryDbContext(options.Options);
    }
}
