using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Sales;

internal sealed partial class SalesService(InventoryDbContext db, StaffIdentity identity, TimeProvider clock, IConfiguration configuration)
{
    private const int PageSize = 25;
    private DateTimeOffset Now => clock.GetUtcNow();

    internal async Task<WorkLocation[]> LocationsAsync(string hash, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandSales(actor);
        var sites = Sites(actor);
        return actor.Profile.Locations.Where(l => sites.Contains(l.Id)).ToArray();
    }

    internal async Task<SaleProduct[]> ProductsAsync(string hash, int locationId, string? q, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        Demand(actor, SalesPermissions.Sell, locationId);
        var term = Clean(q, 80);
        if (term is null || term.Length < 2) return [];
        var code = term.ToUpperInvariant();
        var name = CatalogText.Key(term);
        return await (from stock in db.Stocks.AsNoTracking()
                      let p = stock.Product
                      where stock.LocationId == locationId && p.IsActive &&
                          (p.Sku.Contains(code) || p.Barcode != null && p.Barcode.Contains(code) || p.NameKey.Contains(name))
                      orderby (p.Barcode == code || p.Sku == code) descending, p.NameKey, p.Sku
                      select new SaleProduct(p.Id, p.Sku, p.Name, p.Barcode,
                          p.SizeOption == null ? p.Size : p.SizeOption.Name, p.ColorOption == null ? p.Color : p.ColorOption.Name,
                          p.SalePriceKurus, stock.OnHand - stock.Reserved, db.Set<ProductImage>().Any(i => i.ProductId == p.Id)))
            .Take(30).ToArrayAsync(stop);
    }

    internal async Task<PageResult<SaleRequestRow>> RequestsAsync(string hash, SalesQuery query, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandSales(actor);
        var candidates = VisibleOrders(actor, db.Set<SaleOrder>().AsNoTracking());
        if (query.LocationId is int location)
        {
            if (!Sites(actor).Contains(location)) throw StaffFailure.Denied();
            candidates = candidates.Where(o => o.LocationId == location);
        }
        if (query.Status is { } state) candidates = candidates.Where(o => o.Status == (CheckoutState)state);
        if (Clean(query.Q, 80) is { } q)
        {
            var key = q.ToUpperInvariant();
            var name = CatalogText.Key(q);
            candidates = candidates.Where(o => o.Number.Contains(key) ||
                o.Lines.Any(l => l.Product.Sku.Contains(key) || l.Product.NameKey.Contains(name)));
        }
        var page = Page(query.Page);
        var count = await candidates.CountAsync(stop);
        var range = candidates.OrderByDescending(o => o.UpdatedAt).ThenByDescending(o => o.Id).Skip((page - 1) * PageSize).Take(PageSize);
        return new PageResult<SaleRequestRow>(await OrderRows(range).ToArrayAsync(stop), count, page, PageSize);
    }

    internal async Task<SaleRequestDetail> RequestAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var order = await FindOrderAsync(actor, id, stop);
        var row = await OrderRows(db.Set<SaleOrder>().AsNoTracking().Where(o => o.Id == id)).SingleAsync(stop);
        var items = await (from line in db.Set<SaleOrderLine>().AsNoTracking()
                           where line.OrderId == id
                           let p = line.Product
                           join inventory in db.Stocks on new { line.ProductId, order.LocationId }
                               equals new { inventory.ProductId, inventory.LocationId } into balances
                           from balance in balances.DefaultIfEmpty()
                           let onHand = balance == null ? 0 : balance.OnHand
                           let reserved = balance == null ? 0 : balance.Reserved
                           orderby p.Sku
                           select new SaleRequestItem(p.Id, p.Sku, p.Name,
                               p.SizeOption == null ? p.Size : p.SizeOption!.Name, p.ColorOption == null ? p.Color : p.ColorOption!.Name,
                               line.Quantity, line.QuotedKurus, p.SalePriceKurus, line.QuotedOnHand - line.QuotedReserved,
                               onHand - reserved, p.IsActive,
                               !p.IsActive || p.SalePriceKurus != line.QuotedKurus || onHand != line.QuotedOnHand || reserved != line.QuotedReserved,
                               db.Set<ProductImage>().Any(i => i.ProductId == p.Id))).ToArrayAsync(stop);
        return new SaleRequestDetail(row, order.Version, items, await HistoryAsync(id, null, stop), OrderActions(actor, order));
    }

    internal Task<SaleResult> SaveDraftAsync(string hash, Guid key, int? id, SaveSaleRequest input, CancellationToken stop)
    {
        var lines = input.Lines;
        if (lines is null || lines.Length is 0 or > 50 || lines.Any(l => l is null || l.ProductId < 1 || l.Quantity is < 1 or > 10000)
            || lines.Select(l => l.ProductId).Distinct().Count() != lines.Length)
            throw StaffFailure.Invalid("1–50 farklı ürün ve geçerli miktar girin.");
        var action = id.HasValue ? SalesAction.Edit : SalesAction.Create;
        var items = lines.OrderBy(l => l.ProductId).ToArray();
        var fingerprint = Fingerprint(action, id, input with { Lines = items });
        return WriteAsync(hash, async actor =>
        {
            Demand(actor, SalesPermissions.Sell, input.LocationId);
            if (!actor.Profile.Locations.Any(l => l.Id == input.LocationId && l.Kind == (int)LocationKind.Department))
                throw StaffFailure.Invalid("Satış için atanmış bir reyon seçin.");
            var order = id is int orderId ? await FindOrderAsync(actor, orderId, stop) : null;
            if (order is not null && (!Owns(actor, order) || order.LocationId != input.LocationId)) throw StaffFailure.Denied();
            if (await ReplayAsync(actor, key, fingerprint, stop) is { } previous) return previous;

            if (order is not null)
            {
                if (!OrderActions(actor, order).Contains(action)) throw Stale();
                Version(order.Version, input.ExpectedVersion);
            }
            else if (input.ExpectedVersion.HasValue) throw StaffFailure.Invalid("Yeni talep için sürüm girilmez.");

            var create = order is null;
            order ??= new SaleOrder
            {
                Number = "ST-" + Guid.NewGuid().ToString("N").ToUpperInvariant(),
                LocationId = input.LocationId, SellerId = actor.User.Id, CreatedAt = Now
            };
            var ids = items.Select(l => l.ProductId).ToArray();
            foreach (var removed in order.Lines.Where(l => !ids.Contains(l.ProductId)).ToArray())
            {
                order.Lines.Remove(removed);
                db.Remove(removed);
            }
            foreach (var item in items)
            {
                var (product, stock) = await SaleValuesAsync(item.ProductId, order.LocationId, stop);
                if (!product.IsActive || stock is null) throw StaffFailure.Invalid("Ürün satış konumunda etkin değil.");
                var line = order.Lines.SingleOrDefault(l => l.ProductId == item.ProductId);
                if (line is null)
                {
                    line = new SaleOrderLine { ProductId = item.ProductId };
                    order.Lines.Add(line);
                }
                line.Quantity = item.Quantity;
                line.Quote(product.SalePriceKurus, stock.OnHand, stock.Reserved);
            }
            order.MoveTo(order.Status, Now);
            if (create) db.Add(order); else Touch(order);
            return await RecordAsync(actor, order, action, key, fingerprint, null, stop);
        }, stop);
    }

    private IQueryable<SaleRequestRow> OrderRows(IQueryable<SaleOrder> values) =>
        from order in values
        join seller in db.Set<User>() on order.SellerId equals seller.Id
        orderby order.UpdatedAt descending, order.Id descending
        select new SaleRequestRow(order.Id, order.Number, order.LocationId, order.Location.Name, seller.DisplayName,
            (SaleStatus)order.Status, order.Lines.Sum(l => l.Quantity * l.QuotedKurus), order.UpdatedAt,
            db.Set<RegisterSale>().Where(x => x.OrderId == order.Id).Select(x => (int?)x.Id).FirstOrDefault());

    private async Task<SaleOrder> FindOrderAsync(StaffActor actor, int id, CancellationToken stop)
    {
        DemandSales(actor);
        return await VisibleOrders(actor, db.Set<SaleOrder>()).Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, stop)
            ?? throw StaffFailure.Missing();
    }

    private async Task<(Product Product, InventoryStock? Stock)> SaleValuesAsync(int productId, int locationId, CancellationToken stop)
    {
        var product = await db.Products.Include(p => p.SizeOption).Include(p => p.ColorOption).SingleOrDefaultAsync(p => p.Id == productId, stop)
            ?? throw StaffFailure.Missing();
        var stock = await db.Stocks.FindAsync([productId, locationId], stop);
        return (product, stock);
    }

    private async Task<SaleHistory[]> HistoryAsync(int order, int? refund, CancellationToken stop) =>
        await (from entry in db.Set<SalesEvent>().AsNoTracking()
               join employee in db.Set<User>() on entry.ActorId equals employee.Id
               where entry.OrderId == order && entry.RefundId == refund
               orderby entry.Id
               select new SaleHistory((SalesAction)entry.Action, employee.DisplayName, entry.At, entry.Note, entry.Recommendation))
            .ToArrayAsync(stop);

    private async Task<SaleResult> RecordAsync(StaffActor actor, SaleOrder order, SalesAction action, Guid key, string fingerprint,
        string? reason, CancellationToken stop, RegisterSale? sale = null, SaleSlip? slip = null, SaleRefund? refund = null, bool? recommendation = null)
    {
        await db.SaveChangesAsync(stop);
        var entry = new SalesEvent
        {
            OrderId = order.Id, RefundId = refund?.Id, ActorId = actor.User.Id, Action = (int)action, Key = key, Fingerprint = fingerprint,
            Note = reason, Recommendation = recommendation, At = Now, Result = ""
        };
        db.Add(entry);
        db.Add(new AuditLog
        {
            ActorUserId = actor.User.Id, LocationId = order.LocationId,
            Action = action == SalesAction.Confirm && sale is null ? "sales-review-required" : "sales-" + action.ToString().ToLowerInvariant(),
            Reference = refund is null ? slip?.Number ?? order.Number : $"refund:{refund.Id}", OccurredAt = Now
        });
        await db.SaveChangesAsync(stop);
        var result = new SaleResult(order.Id, (SaleStatus)order.Status, entry.Id, refund?.Version ?? order.Version,
            sale?.Id, slip?.Number, refund?.Id, refund is null ? null : (ReturnStatus)refund.Status);
        entry.Result = JsonSerializer.Serialize(result);
        return result;
    }

    private async Task<SaleResult?> ReplayAsync(StaffActor actor, Guid key, string fingerprint, CancellationToken stop)
    {
        var saved = await db.Set<SalesEvent>().AsNoTracking().SingleOrDefaultAsync(e => e.ActorId == actor.User.Id && e.Key == key, stop);
        if (saved is null) return null;
        if (saved.Fingerprint != fingerprint) throw StaffFailure.Conflict("İşlem anahtarı farklı bir istek için kullanıldı.");
        return JsonSerializer.Deserialize<SaleResult>(saved.Result) ?? throw new InvalidOperationException("Missing sales result.");
    }

    private async Task<T> WriteAsync<T>(string hash, Func<StaffActor, Task<T>> action, CancellationToken stop)
    {
        try { return await identity.InventoryWriteAsync(hash, action, stop); }
        catch (DbUpdateConcurrencyException) { throw Stale(); }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" or "23514" })
        { throw StaffFailure.Conflict("Satış, iade veya stok hareketi mevcut kayıtla çakışıyor."); }
        catch (PostgresException e) when (e.SqlState is "23514" or "40001" or "40P01")
        { throw StaffFailure.Conflict("Satış işlemi tamamlanamadı. Listeyi yenileyin."); }
    }

    private void Touch(SaleOrder order) => db.Entry(order).Property(o => o.UpdatedAt).IsModified = true;
    private static int Page(int? page) => page is null ? 1 : page is >= 1 and <= 100_000 ? page.Value : throw StaffFailure.Invalid("Sayfa geçersiz.");
    private static StaffFailure Stale() => StaffFailure.Conflict("Talep değişti. Listeyi yenileyin.");
    private static void Version(uint actual, uint? expected) { if (actual != expected) throw Stale(); }
    private static string Fingerprint<T>(SalesAction action, int? id, T input) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { action, id, input })));
    private static string? Clean(string? text, int limit)
    {
        var s = text?.Trim();
        if (s?.Length > limit || s?.Contains('\0') == true) throw StaffFailure.Invalid("Metin geçersiz.");
        return string.IsNullOrEmpty(s) ? null : s;
    }

    private static string Reason(string? text) => Clean(text, 500) ?? throw StaffFailure.Invalid("Gerekçe zorunludur.");
}
