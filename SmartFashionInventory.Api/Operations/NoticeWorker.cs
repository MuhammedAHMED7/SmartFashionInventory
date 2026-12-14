using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed class NoticeWorker(IServiceScopeFactory scopes, IHubContext<NotificationHub> hub, NoticeConnections connections,
    TimeProvider clock, ILogger<NoticeWorker> logger, IConfiguration config, DatabaseConfiguration database) : BackgroundService
{
    private bool _storageReady;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        if (!database.IsConfigured) return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                await ValidateConnectionsAsync(null, stop);
                if (config.GetValue("Notifications:WorkerEnabled", true) && (_storageReady || await StorageReadyAsync(stop)))
                    for (var i = 0; i < 24 && await ProcessAsync(stop); i++) { }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    private async Task<bool> StorageReadyAsync(CancellationToken stop)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            await db.Database.OpenConnectionAsync(stop);
            await using var check = db.Database.GetDbConnection().CreateCommand();
            check.CommandText = """
                SELECT COALESCE(has_table_privilege(to_regclass('sfi_v3."NoticeOutbox"'),'SELECT'),false)
                    AND COALESCE(has_column_privilege(to_regclass('sfi_v3."NoticeOutbox"'),'CompletedAt','UPDATE'),false)
                """;
            return _storageReady = await check.ExecuteScalarAsync(stop) is true;
        }
        catch (Exception) when (!stop.IsCancellationRequested) { return false; }
    }

    private async Task<bool> ProcessAsync(CancellationToken stop)
    {
        var id = 0;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
            var now = clock.GetUtcNow();
            await using var transaction = await db.Database.BeginTransactionAsync(stop);
            // Materialization and dispatch use different commits. The worker may replay a signal.
            var rows = await db.Set<NoticeOutbox>().FromSqlInterpolated($"""
                SELECT * FROM sfi_v3."NoticeOutbox"
                WHERE "CompletedAt" IS NULL AND "NextAttemptAt" <= {now}
                ORDER BY "NextAttemptAt","Id" LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(stop);
            if (rows.Count == 0) return false;
            var item = rows[0];
            id = item.Id;
            if (item.MaterializedAt is null)
            {
                var notice = await scope.ServiceProvider.GetRequiredService<NoticeFactory>().CreateAsync(item, stop);
                if (notice is not null) await MaterializeAsync(db, notice, stop);
                item.MaterializedAt = now;
                if (notice is null) item.CompletedAt = now;
            }
            else
            {
                var notice = await db.Set<Notice>().AsNoTracking().SingleAsync(n => n.OutboxId == item.Id, stop);
                var recipients = await db.Set<NoticeRecipient>().Where(r => r.NoticeId == notice.Id)
                    .Select(r => r.UserId).ToArrayAsync(stop);
                var targets = (await ValidateConnectionsAsync(recipients, stop)).Where(pair =>
                    NoticePolicy.Visible(pair.Actor).Compile()(notice)).Select(pair => pair.Connection.Id).ToArray();
                if (targets.Length != 0)
                    await hub.Clients.Clients(targets).SendAsync("NoticeChanged", notice.Id, stop);
                item.CompletedAt = now;
            }
            item.ErrorCode = null;
            await db.SaveChangesAsync(stop);
            await transaction.CommitAsync(stop);
            return true;
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { throw; }
        catch (Exception e) when (id == 0 && e is PostgresException { SqlState: "42P01" or "42501" })
        {
            _storageReady = false;
            return false;
        }
        catch (Exception)
        {
            if (id == 0) { logger.LogDebug("Notice processing is unavailable."); return false; }
            logger.LogWarning("Notice dispatch will be retried for outbox {OutboxId}.", id);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
                var failed = await db.Set<NoticeOutbox>().FirstOrDefaultAsync(x => x.Id == id && x.CompletedAt == null, stop);
                if (failed is not null)
                {
                    failed.Attempts++;
                    failed.ErrorCode = "dispatch-retry";
                    failed.NextAttemptAt = clock.GetUtcNow().AddSeconds(Math.Min(300, 1 << Math.Min(failed.Attempts, 8)));
                    await db.SaveChangesAsync(stop);
                }
            }
            catch (Exception) when (!stop.IsCancellationRequested) { logger.LogDebug("Notice retry state is temporarily unavailable."); }
            return false;
        }
    }

    private async Task MaterializeAsync(InventoryDbContext db, Notice notice, CancellationToken stop)
    {
        var candidates = await db.Set<User>().Where(u => u.Status == AccountStatus.Active &&
                (u.RoleId == StaffRules.Manager || u.Id == notice.OwnerId || db.Set<UserLocationAssignment>().Any(a =>
                    a.UserId == u.Id && (a.LocationId == notice.PrimarySite || a.LocationId == notice.SecondarySite))))
            .Select(u => u.Id).ToArrayAsync(stop);
        db.Add(notice);
        await using var lookup = scopes.CreateAsyncScope();
        var reader = lookup.ServiceProvider.GetRequiredService<StaffIdentity>();
        foreach (var user in candidates)
        {
            var actor = await reader.LoadActorAsync(user, stop);
            if (actor is not null && NoticePolicy.Visible(actor).Compile()(notice))
                db.Add(new NoticeRecipient { Notice = notice, UserId = user });
        }
        if (notice.Audience == NoticeAudience.Account && notice.OwnerId is int intended && !candidates.Contains(intended))
            db.Add(new NoticeRecipient { Notice = notice, UserId = intended });
    }

    private async Task<List<(NoticeConnection Connection, StaffActor Actor)>> ValidateConnectionsAsync(int[]? recipients, CancellationToken stop)
    {
        var snapshot = connections.Snapshot();
        var selected = recipients is null ? snapshot : snapshot.Where(x => recipients.Contains(x.User)).ToArray();
        var valid = new List<(NoticeConnection, StaffActor)>();
        foreach (var group in selected.GroupBy(x => x.AccessHash))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var identity = scope.ServiceProvider.GetRequiredService<StaffIdentity>();
                var actor = await identity.InventoryActorAsync(group.Key, stop);
                var signature = NoticePolicy.SessionScope(actor);
                foreach (var connection in group)
                {
                    if (connection.Scope == signature) valid.Add((connection, actor)); else Disconnect(connection);
                }
            }
            catch (StaffFailure) { foreach (var connection in group) Disconnect(connection); }
            catch (Exception) when (!stop.IsCancellationRequested)
            { foreach (var connection in group) Disconnect(connection); }
        }
        return valid;
    }

    private void Disconnect(NoticeConnection connection)
    {
        connections.Remove(connection.Id);
        connection.Abort();
    }
}
