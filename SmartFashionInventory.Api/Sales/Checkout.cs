using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Sales;

internal sealed partial class SalesService
{
    internal Task<SaleResult> CheckoutAsync(string hash, Guid key, int id, SalesAction action, SaleCommand input, CancellationToken stop)
    {
        var note = action is SalesAction.Reject or SalesAction.Cancel ? Reason(input.Reason) : Clean(input.Reason, 500);
        if (input.RecommendApproval.HasValue) throw StaffFailure.Invalid("Bu işlem için öneri girilemez.");
        var fingerprint = Fingerprint(action, id, input with { Reason = note });
        return WriteAsync(hash, async actor =>
        {
            var order = await FindOrderAsync(actor, id, stop);
            if (!OrderScope(actor, order, action)) throw StaffFailure.Denied();
            if (await ReplayAsync(actor, key, fingerprint, stop) is { } existing) return existing;
            Version(order.Version, input.ExpectedVersion);
            if (!OrderActions(actor, order).Contains(action)) throw Stale();

            RegisterSale? sale = null;
            SaleSlip? slip = null;
            switch (action)
            {
                case SalesAction.Send:
                    foreach (var line in order.Lines.OrderBy(l => l.ProductId))
                    {
                        var (product, stock) = await SaleValuesAsync(line.ProductId, order.LocationId, stop);
                        if (!product.IsActive || stock is null || line.Quantity > stock.Available)
                            throw StaffFailure.Conflict("Sepetteki ürün ya da kullanılabilir stok değişti. Sepeti güncelleyin.");
                        line.Quote(product.SalePriceKurus, stock.OnHand, stock.Reserved);
                    }
                    order.MoveTo(CheckoutState.Queued, Now);
                    break;
                case SalesAction.Confirm:
                    (sale, slip) = await ConfirmAsync(actor, order, stop);
                    if (sale is null) note = "Fiyat, stok veya ürün durumu değişti. Talep yeniden incelenmelidir.";
                    break;
                case SalesAction.Cancel:
                    order.MoveTo(CheckoutState.Cancelled, Now);
                    break;
                case SalesAction.Reject:
                    order.MoveTo(CheckoutState.Rejected, Now);
                    break;
            }
            Touch(order);
            return await RecordAsync(actor, order, action, key, fingerprint, note, stop, sale, slip);
        }, stop);
    }

    private async Task<(RegisterSale?, SaleSlip?)> ConfirmAsync(StaffActor actor, SaleOrder order, CancellationToken stop)
    {
        var cart = new List<(SaleOrderLine Line, Product Product, InventoryStock Stock)>();
        foreach (var line in order.Lines.OrderBy(l => l.ProductId))
        {
            var (product, stock) = await SaleValuesAsync(line.ProductId, order.LocationId, stop);
            if (!product.IsActive || stock is null || product.SalePriceKurus != line.QuotedKurus ||
                stock.OnHand != line.QuotedOnHand || stock.Reserved != line.QuotedReserved || stock.Available < line.Quantity)
            {
                order.MoveTo(CheckoutState.NeedsReview, Now);
                return (null, null);
            }
            cart.Add((line, product, stock));
        }

        var at = Now;
        var sale = new RegisterSale
        {
            OrderId = order.Id, CashierId = actor.User.Id, At = at,
            GrossKurus = cart.Sum(x => checked(x.Line.Quantity * x.Product.SalePriceKurus))
        };
        foreach (var (line, product, stock) in cart)
        {
            var movement = StockMovement.Retail(stock, StockMovementKind.RetailSale, line.Quantity,
                $"retail:{order.Id}:{product.Id}", actor.User.Id, at, order.Number);
            sale.Lines.Add(new RegisterSaleLine
            {
                ProductId = product.Id, Sku = product.Sku, Name = product.Name, Size = product.SizeOption?.Name ?? product.Size,
                Color = product.ColorOption?.Name ?? product.Color, Quantity = line.Quantity, UnitKurus = product.SalePriceKurus,
                Movement = movement
            });
        }
        order.MoveTo(CheckoutState.Completed, at);
        db.Add(sale);
        await db.SaveChangesAsync(stop);
        var seller = await db.Set<User>().AsNoTracking().Where(u => u.Id == order.SellerId).Select(u => u.DisplayName).SingleAsync(stop);
        var location = await db.Set<InventoryLocation>().AsNoTracking().Where(l => l.Id == order.LocationId).Select(l => l.Name).SingleAsync(stop);
        var store = configuration["StoreBranding:DisplayName"]?.Trim();
        var slip = new SaleSlip
        {
            SaleId = sale.Id, Number = $"SF-{sale.Id:D10}", Seller = seller, Cashier = actor.User.DisplayName, Location = location,
            StoreName = string.IsNullOrEmpty(store) || store.Length > 160 ? "SmartFashionInventory" : store
        };
        db.Add(slip);
        return (sale, slip);
    }

    internal async Task<SaleReceipt> ReceiptAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var sale = await FindSaleAsync(actor, id, stop);
        var slip = await db.Set<SaleSlip>().AsNoTracking().SingleAsync(s => s.SaleId == id, stop);
        var returned = await ReturnedAsync(id, stop);
        var items = sale.Lines.OrderBy(l => l.Sku).Select(l => new SoldItem(l.Id, l.ProductId, l.Sku, l.Name, l.Size, l.Color,
            l.Quantity, l.UnitKurus, l.Quantity * l.UnitKurus, returned.GetValueOrDefault(l.Id))).ToArray();
        var cents = items.Sum(l => l.Returned * l.UnitKurus);
        var refunds = await RefundRows(db.Set<SaleRefund>().AsNoTracking().Where(r => r.SaleId == id)).ToArrayAsync(stop);
        return new SaleReceipt(sale.Id, sale.OrderId, slip.Number, slip.StoreName, sale.At, slip.Seller, slip.Cashier, slip.Location,
            sale.GrossKurus, cents, sale.GrossKurus - cents, items, refunds,
            ReturnScope(actor, sale.Order.LocationId, SalesAction.OpenReturn) && items.Any(x => x.Returned < x.Quantity));
    }

    private async Task<RegisterSale> FindSaleAsync(StaffActor actor, int id, CancellationToken stop)
    {
        DemandSales(actor);
        return await VisibleSales(actor, db.Set<RegisterSale>()).Include(x => x.Order).Include(x => x.Lines)
            .SingleOrDefaultAsync(x => x.Id == id, stop) ?? throw StaffFailure.Missing();
    }
}
