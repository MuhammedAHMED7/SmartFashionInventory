using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Inventory;

internal sealed partial class CatalogService
{
    internal async Task<PageResult<StockRow>> StocksAsync(string hash, InventoryQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var sites = LocationScope(actor, InventoryPermissions.InventoryRead, input.LocationId);
        var products = FilterProducts(db.Products.AsNoTracking(), input);
        var values = db.Stocks.AsNoTracking().Where(s => sites.Contains(s.LocationId) && products.Any(p => p.Id == s.ProductId));
        if (input.Low is bool low) values = values.Where(s => (s.OnHand - s.Reserved <= s.LowStockThreshold) == low);
        var ordered = input.Sort switch
        {
            "price" => Sort(values, s => s.Product.SalePriceKurus, input.Desc == true),
            "name" => Sort(values, s => s.Product.NameKey, input.Desc == true),
            "available" => Sort(values, s => s.OnHand - s.Reserved, input.Desc == true),
            "onHand" => Sort(values, s => s.OnHand, input.Desc == true),
            "location" => Sort(values, s => s.Location.Name, input.Desc == true),
            _ => Sort(values, s => s.Product.Sku, input.Desc == true)
        };
        return await PageAsync(StockProjection(ordered.ThenBy(s => s.ProductId).ThenBy(s => s.LocationId)), input, stop);
    }

    internal async Task<StockRow> BalanceAsync(string hash, int productId, int locationId, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        LocationScope(actor, InventoryPermissions.InventoryRead, locationId);
        var balance = await StockProjection(db.Stocks.AsNoTracking().Where(s => s.ProductId == productId && s.LocationId == locationId))
            .SingleOrDefaultAsync(stop);
        if (balance is not null) return balance;
        if (!actor.IsOwner) throw StaffFailure.Missing();
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Id == productId, stop) ?? throw StaffFailure.Missing();
        return new StockRow(productId, product.Sku, product.Name, locationId, actor.Profile.Locations.Single(l => l.Id == locationId).Name,
            0, 0, 0, 0, true, 0);
    }

    internal async Task<StockRow> ThresholdAsync(string hash, int productId, int locationId, SaveStockThreshold input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            LocationScope(actor, InventoryPermissions.InventoryRead, locationId);
            if (input.Limit < 0) throw StaffFailure.Invalid("Kritik stok limiti negatif olamaz.");
            var stock = await GetStockAsync(productId, locationId, stop) ?? throw StaffFailure.Missing();
            if (Version(stock) != input.ExpectedVersion) throw Stale();
            stock.SetThreshold(input.Limit);
            Audit("inventory-threshold-changed", actor, $"inventory:product:{productId}", locationId);
            await db.SaveChangesAsync(stop);
            return await StockProjection(db.Stocks.AsNoTracking().Where(s => s.ProductId == productId && s.LocationId == locationId))
                .SingleAsync(stop);
        }, stop);

    internal async Task<PageResult<StockMovementRow>> MovementsAsync(string hash, InventoryQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var sites = LocationScope(actor, InventoryPermissions.InventoryRead, input.LocationId);
        var products = FilterProducts(db.Products.AsNoTracking(), input);
        var values = db.Movements.AsNoTracking().Where(m => sites.Contains(m.LocationId) && products.Any(p => p.Id == m.ProductId));
        var query = from m in values
                    join user in db.Set<User>().AsNoTracking() on m.ActorUserId equals user.Id into actors
                    from user in actors.DefaultIfEmpty()
                    orderby m.OccurredAt descending, m.Id descending
                    select new StockMovementRow(m.Id, m.ProductId, m.Stock.Product.Sku, m.Stock.Product.Name,
                        m.LocationId, m.Stock.Location.Name, m.Kind.ToString(), m.Delta, m.Before, m.After, m.ActorUserId,
                        user == null ? null : user.DisplayName, m.OccurredAt, m.Reason, m.Reference, m.Document, m.OriginalMovementId);
        return await PageAsync(query, input, stop);
    }

    internal async Task<PageResult<StockAdjustmentRow>> AdjustmentsAsync(string hash, InventoryQuery input, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var sites = LocationScope(actor, InventoryPermissions.Propose, input.LocationId);
        var products = FilterProducts(db.Products.AsNoTracking(), input);
        var values = db.Set<InventoryAdjustment>().AsNoTracking().Where(a => sites.Contains(a.LocationId) &&
            (actor.IsOwner || a.RequestedBy == actor.User.Id) && products.Any(p => p.Id == a.ProductId));
        return await PageAsync(AdjustmentProjection(values.OrderBy(a => a.Status).ThenByDescending(a => a.Id)), input, stop);
    }

    internal async Task<StockAdjustmentRow> ProposeAsync(string hash, Guid key, ProposeStockAdjustment input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            LocationScope(actor, InventoryPermissions.Propose, input.LocationId);
            var reason = Required(input.Reason, 500);
            var document = Optional(input.Document, 100);
            var set = db.Set<InventoryAdjustment>();
            var existing = await set.AsNoTracking().SingleOrDefaultAsync(a => a.RequestedBy == actor.User.Id && a.RequestKey == key, stop);
            if (existing is not null)
            {
                if (existing.ProductId != input.ProductId || existing.LocationId != input.LocationId || existing.Delta != input.Delta ||
                    existing.Reason != reason || existing.Document != document || existing.ExpectedVersion != input.ExpectedVersion ||
                    existing.OriginalMovementId != input.OriginalMovementId)
                    throw StaffFailure.Conflict("Bu işlem anahtarı farklı bir istek için kullanıldı.");
                return await AdjustmentByIdAsync(existing.Id, stop);
            }

            var product = await FindProductAsync(input.ProductId, stop);
            if (!product.IsActive && !input.OriginalMovementId.HasValue) throw StaffFailure.Conflict("Ürün pasif.");
            var stock = await GetStockAsync(input.ProductId, input.LocationId, stop);
            if (stock is null && !actor.IsOwner) throw StaffFailure.Missing();
            if (Version(stock) != input.ExpectedVersion) throw Stale();
            ValidateDelta(stock, input.Delta);
            await CheckOriginalAsync(input.ProductId, input.LocationId, input.Delta, input.OriginalMovementId, stop);
            var adjustment = new InventoryAdjustment
            {
                ProductId = input.ProductId, LocationId = input.LocationId, Delta = input.Delta, Reason = reason,
                Document = document, OriginalMovementId = input.OriginalMovementId, ExpectedVersion = input.ExpectedVersion,
                RequestKey = key, RequestedBy = actor.User.Id, RequestedAt = Now
            };
            set.Add(adjustment);
            await db.SaveChangesAsync(stop);
            Audit("inventory-adjustment-requested", actor, $"inventory:adjustment:{adjustment.Id}", input.LocationId);
            return await AdjustmentByIdAsync(adjustment.Id, stop);
        }, stop);

    internal async Task<StockAdjustmentRow> DecideAsync(string hash, int id, Guid key, DecideStockAdjustment input, CancellationToken stop) =>
        await WriteAsync(hash, async actor =>
        {
            actor.DemandOwner();
            actor.Scope(InventoryPermissions.Approve);
            var reason = Required(input.Reason, 500);
            var adjustment = await db.Set<InventoryAdjustment>().FindAsync([id], stop) ?? throw StaffFailure.Missing();
            LocationScope(actor, InventoryPermissions.Approve, adjustment.LocationId);
            if (adjustment.Status != AdjustmentState.Pending)
            {
                if (adjustment.DecidedBy == actor.User.Id && adjustment.DecisionKey == key && adjustment.DecisionReason == reason &&
                    (adjustment.Status == AdjustmentState.Approved) == input.Approve)
                    return await AdjustmentByIdAsync(id, stop);
                throw StaffFailure.Conflict("Düzeltme isteği daha önce sonuçlandırıldı.");
            }

            StockMovement? movement = null;
            if (input.Approve)
            {
                var product = await FindProductAsync(adjustment.ProductId, stop);
                if (!product.IsActive && !adjustment.OriginalMovementId.HasValue) throw StaffFailure.Conflict("Ürün pasif.");
                var stock = await GetStockAsync(adjustment.ProductId, adjustment.LocationId, stop);
                if (Version(stock) != adjustment.ExpectedVersion) throw Stale();
                ValidateDelta(stock, adjustment.Delta);
                await CheckOriginalAsync(adjustment.ProductId, adjustment.LocationId, adjustment.Delta, adjustment.OriginalMovementId, stop);
                if (stock is null)
                {
                    var location = await db.Set<InventoryLocation>().FindAsync([adjustment.LocationId], stop) ?? throw StaffFailure.Missing();
                    stock = new InventoryStock(product, location, 0, 0);
                    db.Stocks.Add(stock);
                }
                movement = StockMovement.Adjust(stock, adjustment.Delta, $"adjustment:{adjustment.Id}", actor.User.Id,
                    Now, adjustment.Reason, adjustment.Document, adjustment.OriginalMovementId);
                db.Movements.Add(movement);
                await db.SaveChangesAsync(stop);
            }

            adjustment.Decide(input.Approve, actor.User.Id, Now, key, reason, movement);
            Audit(input.Approve ? "inventory-adjustment-approved" : "inventory-adjustment-rejected",
                actor, $"inventory:adjustment:{adjustment.Id}", adjustment.LocationId);
            await db.SaveChangesAsync(stop);
            return await AdjustmentByIdAsync(id, stop);
        }, stop);

    private async Task CheckOriginalAsync(int product, int location, int delta, int? original, CancellationToken stop)
    {
        if (original is not int id) return;
        var movement = await db.Movements.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id &&
            m.ProductId == product && m.LocationId == location, stop);
        if (movement is null) throw StaffFailure.Missing();
        if (movement.Kind is not (StockMovementKind.Opening or StockMovementKind.Adjustment or StockMovementKind.PurchaseReceipt) || -(long)movement.Delta != delta ||
            await db.Movements.AnyAsync(m => m.OriginalMovementId == id, stop))
            throw StaffFailure.Conflict("Karşı hareket, düzeltilmemiş bir hareketin miktarını tam olarak ters çevirmelidir.");
    }

    private static void ValidateDelta(InventoryStock? stock, int delta)
    {
        var balance = (long)(stock?.OnHand ?? 0) + delta;
        if (delta == 0 || balance > int.MaxValue || balance < (stock?.Reserved ?? 0))
            throw StaffFailure.Invalid("Miktar geçersiz; stok rezerve miktarın altına inemez.");
    }

    private async Task<InventoryStock?> GetStockAsync(int product, int location, CancellationToken stop) =>
        await db.Stocks.FindAsync([product, location], stop);

    private uint Version(InventoryStock? stock) => stock is null ? 0 : db.Entry(stock).Property<uint>("Version").CurrentValue;

    private IQueryable<StockRow> StockProjection(IQueryable<InventoryStock> query) => query.Select(s =>
        new StockRow(s.ProductId, s.Product.Sku, s.Product.Name, s.LocationId, s.Location.Name, s.OnHand, s.Reserved,
            s.OnHand - s.Reserved, s.LowStockThreshold, s.OnHand - s.Reserved <= s.LowStockThreshold, EF.Property<uint>(s, "Version"),
            s.Product.SizeOption == null ? s.Product.Size : s.Product.SizeOption.Name,
            s.Product.ColorOption == null ? s.Product.Color : s.Product.ColorOption.Name, s.Product.SalePriceKurus,
            db.Set<ProductImage>().Any(i => i.ProductId == s.ProductId)));

    private Task<StockAdjustmentRow> AdjustmentByIdAsync(int id, CancellationToken stop) =>
        AdjustmentProjection(db.Set<InventoryAdjustment>().AsNoTracking().Where(a => a.Id == id)).SingleAsync(stop);

    private IQueryable<StockAdjustmentRow> AdjustmentProjection(IQueryable<InventoryAdjustment> query) =>
        from a in query
        join product in db.Products on a.ProductId equals product.Id
        join location in db.Set<InventoryLocation>() on a.LocationId equals location.Id
        select new StockAdjustmentRow(a.Id, product.Id, product.Sku, product.Name, location.Id, location.Name, a.Delta, a.Reason,
            a.Document, a.OriginalMovementId, (uint)a.ExpectedVersion, a.RequestKey, a.RequestedBy, a.RequestedAt, a.Status.ToString(),
            a.DecidedBy, a.DecidedAt, a.DecisionReason, a.MovementId, a.ResultOnHand);
}
