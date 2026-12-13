using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace SmartFashionInventory.Api.Infrastructure;

internal sealed class PostgresReadiness(
    DatabaseConfiguration configuration, IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!configuration.IsConfigured)
        {
            return HealthCheckResult.Unhealthy("Database configuration was not accepted.");
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        try
        {
            var latest = database.Database.GetMigrations().Last();
            // Check a business-side marker as well as the history, so an empty database stays unready.
            var applied = await database.Database.GetAppliedMigrationsAsync(cancellationToken);
            if (!applied.Contains(latest, StringComparer.Ordinal))
            {
                return HealthCheckResult.Unhealthy("The current V3 migration was not found.");
            }

            _ = await database.Products.AnyAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (PostgresException error)
        {
            return HealthCheckResult.Unhealthy($"PostgreSQL readiness failed (SQLSTATE {error.SqlState}).");
        }
        catch (Exception error)
        {
            return HealthCheckResult.Unhealthy($"Database readiness failed ({error.GetType().Name}).");
        }
    }
}
