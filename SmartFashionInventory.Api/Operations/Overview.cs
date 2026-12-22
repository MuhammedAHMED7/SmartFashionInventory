using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal sealed partial class ReportService
{
    internal async Task<WorkspaceOverview> OverviewAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var inventory = NoticePolicy.Scope(actor, InventoryPermissions.InventoryRead);
        var catalog = NoticePolicy.Scope(actor, InventoryPermissions.CatalogRead);
        var categories = await db.Stocks.AsNoTracking()
            .Where(s => inventory.Contains(s.LocationId))
            .GroupBy(s => s.Product.Category.Name)
            .Select(g => new TrendPoint(g.Key, g.Sum(s => (long)s.OnHand - s.Reserved)))
            .ToArrayAsync(stop);
        categories = categories.OrderByDescending(x => x.Value).ThenBy(x => x.Label).ToArray();

        var selling = NoticePolicy.Scope(actor, SalesPermissions.Sell);
        var checkout = NoticePolicy.Scope(actor, SalesPermissions.Checkout);
        var owner = actor.IsOwner;
        if (!owner && selling.Length == 0 && checkout.Length == 0)
            return new([], [], categories, [], []);

        var userId = actor.User.Id;
        var sales = db.Set<RegisterSale>().AsNoTracking().Where(s => owner ||
            selling.Contains(s.Order.LocationId) && s.Order.SellerId == userId ||
            checkout.Contains(s.Order.LocationId) && s.CashierId == userId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Istanbul).DateTime);
        DateTimeOffset Start(int offset) => TimeZoneInfo.ConvertTimeToUtc(today.AddDays(offset).ToDateTime(TimeOnly.MinValue), Istanbul);
        var start = Start(-6);
        var end = Start(1);
        var month = Start(-29);
        var recent = sales.Where(s => s.At >= start && s.At < end);
        var daily = await recent.GroupBy(s => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(s.At.UtcDateTime, "Europe/Istanbul").Date)
            .Select(g => new { Day = g.Key, Gross = g.Sum(x => x.GrossKurus),
                Units = g.Sum(x => x.Lines.Sum(l => (long)l.Quantity)) }).ToArrayAsync(stop);
        var current = daily.SingleOrDefault(d => DateOnly.FromDateTime(d.Day) == today);
        var week = Enumerable.Range(0, 7).Select(i => today.AddDays(-i)).Select(day =>
            new TrendPoint(day.ToString("dd.MM"), daily.FirstOrDefault(d => DateOnly.FromDateTime(d.Day) == day)?.Units ?? 0)).ToArray();

        var ranked = sales.Where(s => s.At >= month && s.At < end).SelectMany(s => s.Lines)
            .GroupBy(l => l.ProductId).Select(g => new { Id = g.Key, Units = g.Sum(l => (long)l.Quantity) });
        var popular = await (from rank in ranked
            join p in db.Products on rank.Id equals p.Id
            where owner || db.Stocks.Any(b => b.ProductId == p.Id && catalog.Contains(b.LocationId))
            orderby rank.Units descending, p.Id
            select new PopularItem(p.Id, p.Name, p.Sku, rank.Units, p.SalePriceKurus,
                db.Set<ProductImage>().Any(i => i.ProductId == p.Id))).Take(!owner && selling.Length > 0 ? 4 : 3).ToArrayAsync(stop);
        var events = sales.Select(s => new { s.At, s.Id, Queued = false, Units = s.Lines.Sum(l => l.Quantity) });
        if (!owner && selling.Length > 0)
        {
            var waiting = db.Set<SaleOrder>().AsNoTracking()
                .Where(o => o.SellerId == userId && selling.Contains(o.LocationId) && o.Status == CheckoutState.Queued)
                .Select(o => new { At = o.UpdatedAt, o.Id, Queued = true, Units = o.Lines.Sum(l => l.Quantity) });
            events = events.Concat(waiting);
        }
        var latest = await events.OrderByDescending(s => s.At).ThenByDescending(s => s.Id).Take(2).ToArrayAsync(stop);
        var activity = latest.Select(s => $"{TimeZoneInfo.ConvertTime(s.At, Istanbul):dd.MM HH:mm}  ·  " +
            (s.Queued ? "Satış kasaya gönderildi" : $"Satış tamamlandı ({s.Units} adet)")).ToArray();
        return new([new("Bugünkü satış adedi", current?.Units ?? 0),
            new("Bugünkü satış tutarı", current?.Gross ?? 0, true)], week, categories, popular, activity);
    }
}
