using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed class NoticeQuery
{
    [FromQuery] public int? Page { get; set; }
    [FromQuery] public bool? Unread { get; set; }
    [FromQuery] public string? Kind { get; set; }
    [FromQuery] public string? Q { get; set; }
    [FromQuery] public DateTimeOffset? From { get; set; }
    [FromQuery] public DateTimeOffset? Until { get; set; }
}

internal static class NoticeApi
{
    internal static void MapNotices(this WebApplication app)
    {
        app.MapHub<NotificationHub>("/hubs/notifications", options => options.AllowStatefulReconnects = false).RequireAuthorization();
        var routes = app.MapGroup("/api/v1/notifications").RequireAuthorization();
        routes.MapGet("/", (HttpContext ctx, NoticeService svc, [AsParameters] NoticeQuery q, CancellationToken stop) =>
            svc.ListAsync(StaffEndpoints.Hash(ctx), q, stop));
        routes.MapGet("/count", (HttpContext ctx, NoticeService svc, CancellationToken stop) =>
            svc.CountAsync(StaffEndpoints.Hash(ctx), stop));
        routes.MapGet("/{id:int}/target", (HttpContext ctx, NoticeService svc, int id, CancellationToken stop) =>
            svc.OpenAsync(StaffEndpoints.Hash(ctx), id, stop));
        routes.MapPost("/{id:int}/read", async (HttpContext ctx, NoticeService svc, int id, CancellationToken stop) =>
        {
            await svc.ReadAsync(StaffEndpoints.Hash(ctx), id, stop);
            return Results.NoContent();
        });
        routes.MapPost("/read-all", async (HttpContext ctx, NoticeService svc, CancellationToken stop) =>
        {
            await svc.ReadAsync(StaffEndpoints.Hash(ctx), null, stop);
            return Results.NoContent();
        });
    }
}

internal sealed class NoticeService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock)
{
    private const int Size = 25;

    internal async Task<PageResult<NoticeRow>> ListAsync(string hash, NoticeQuery q, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var page = q.Page ?? 1;
        if (page is < 1 or > 100_000 || q.Q?.Length > 80 || q.Kind?.Length > 80 || q.From >= q.Until)
            throw StaffFailure.Invalid("Bildirim filtresi geçersiz.");
        var rows = Scoped(actor).AsNoTracking();
        if (q.Unread is bool unread) rows = rows.Where(r => (r.ReadAt == null) == unread);
        if (!string.IsNullOrWhiteSpace(q.Kind)) rows = rows.Where(r => r.Notice.Kind == q.Kind);
        if (q.From is { } from) rows = rows.Where(r => r.Notice.CreatedAt >= from.ToUniversalTime());
        if (q.Until is { } until) rows = rows.Where(r => r.Notice.CreatedAt < until.ToUniversalTime());
        if (q.Q?.Trim() is { Length: > 0 } term)
        {
            var pattern = "%" + term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            rows = rows.Where(r => EF.Functions.ILike(r.Notice.Title, pattern, "\\") ||
                EF.Functions.ILike(r.Notice.Body, pattern, "\\"));
        }
        var total = await rows.CountAsync(stop);
        var items = await rows.OrderByDescending(x => x.Notice.CreatedAt).ThenByDescending(x => x.NoticeId)
            .Skip((page - 1) * Size).Take(Size)
            .Select(r => new NoticeRow(r.NoticeId, r.Notice.Kind, r.Notice.Title, r.Notice.Body, (NoticeLevel)r.Notice.Level,
                r.Notice.CreatedAt, r.ReadAt)).ToArrayAsync(stop);
        return new PageResult<NoticeRow>(items, total, page, Size);
    }

    internal async Task<NoticeCount> CountAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        return new NoticeCount(await Scoped(actor).CountAsync(x => x.ReadAt == null, stop));
    }

    internal Task<int> ReadAsync(string hash, int? id, CancellationToken stop) => identity.InventoryWriteAsync(hash, async actor =>
    {
        var own = Scoped(actor);
        if (id is int key)
        {
            own = own.Where(r => r.NoticeId == key);
            if (!await own.AnyAsync(stop)) throw StaffFailure.Missing();
        }
        return await own.Where(r => r.ReadAt == null).ExecuteUpdateAsync(update => update
            .SetProperty(r => r.ReadAt, clock.GetUtcNow()), stop);
    }, stop);

    internal async Task<NoticeDocument> OpenAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var notice = await Scoped(actor).Where(x => x.NoticeId == id).Select(x => x.Notice).SingleOrDefaultAsync(stop)
            ?? throw StaffFailure.Missing();
        var path = notice.Path;
        if (path == "/staff/requests" && notice.OwnerId is int applicant)
        {
            var request = await db.Set<EmployeeRequest>().AsNoTracking().Where(r => r.ApplicantUserId == applicant)
                .Select(r => (int?)r.Id).SingleOrDefaultAsync(stop);
            path = request is null ? null : $"/staff/requests/{request}";
        }
        return new NoticeDocument(notice.Title, notice.Reference, notice.Body, path);
    }

    private IQueryable<NoticeRecipient> Scoped(StaffActor actor)
    {
        var notices = db.Set<Notice>().Where(NoticePolicy.Visible(actor));
        return db.Set<NoticeRecipient>().Where(x => x.UserId == actor.User.Id && notices.Any(n => n.Id == x.NoticeId));
    }
}
