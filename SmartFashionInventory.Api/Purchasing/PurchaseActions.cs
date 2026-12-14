using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Purchasing;

internal sealed partial class PurchasingService
{
    private async Task<PurchaseReceipt?> ApplyAsync(StaffActor actor, PurchaseOrder order, PurchaseAction action,
        string? note, string? document, PurchaseQuantity[] quantities, bool? recommendation, CancellationToken stop)
    {
        if ((action == PurchaseAction.Recommend) != recommendation.HasValue ||
            (action is not (PurchaseAction.Receive or PurchaseAction.ReportDifference) && document is not null) ||
            (action is not (PurchaseAction.Approve or PurchaseAction.Receive or PurchaseAction.ReportDifference) && quantities.Length != 0))
            throw StaffFailure.Invalid("Bu işlem için gönderilen alanlar geçersiz.");

        var lines = order.Lines.ToDictionary(x => x.ProductId);
        if (quantities.Any(x => !lines.ContainsKey(x.ProductId)))
            throw StaffFailure.Invalid("Ürün bu siparişe ait değil.");
        switch (action)
        {
            case PurchaseAction.Submit:
            case PurchaseAction.Order:
                await DemandActiveSupplierAsync(order.SupplierId, stop);
                break;
            case PurchaseAction.Recommend:
            case PurchaseAction.Reject:
                NeedReason(note);
                break;
            case PurchaseAction.Cancel:
                NeedReason(note);
                foreach (var line in lines.Values) line.CancelRemaining();
                break;
            case PurchaseAction.Approve:
                var approved = quantities.Length == 0 ? lines.ToDictionary(x => x.Key, x => x.Value.Requested)
                    : quantities.ToDictionary(x => x.ProductId, x => x.Quantity);
                if (!approved.Values.Any(x => x > 0))
                    throw StaffFailure.Invalid("Onay için pozitif miktar gerekir. Ret işlemini kullanın.");
                if (lines.Values.Any(x => approved.GetValueOrDefault(x.ProductId) < x.Requested)) NeedReason(note);
                foreach (var line in lines.Values)
                {
                    var qty = approved.GetValueOrDefault(line.ProductId);
                    if (qty > line.Requested) throw StaffFailure.Conflict("Onay miktarı istenen miktarı aşamaz.");
                    line.Approve(qty);
                }
                break;
            case PurchaseAction.Receive:
            case PurchaseAction.ReportDifference:
                if (document is null || quantities.Length == 0) throw StaffFailure.Invalid("Belge numarası, ürün ve miktar zorunludur.");
                if (action == PurchaseAction.ReportDifference) NeedReason(note);
                if (quantities.Any(x => x.Quantity > lines[x.ProductId].Remaining))
                    throw StaffFailure.Conflict("Miktar onaylı kalan miktarı aşıyor.");
                if (action == PurchaseAction.Receive)
                    return await ReceiveAsync(actor, order, document, note, lines, quantities, stop);
                break;
        }
        return null;
    }

    private async Task<PurchaseReceipt> ReceiveAsync(StaffActor actor, PurchaseOrder order, string document, string? note,
        Dictionary<int, PurchaseOrderLine> lines, PurchaseQuantity[] quantities, CancellationToken stop)
    {
        if (await db.Set<PurchaseReceipt>().AnyAsync(x => x.SupplierId == order.SupplierId && x.Document == document, stop))
            throw StaffFailure.Conflict("Bu tedarikçinin teslim belgesi daha önce işlendi.");
        var receipt = new PurchaseReceipt
        {
            OrderId = order.Id, SupplierId = order.SupplierId, WarehouseId = order.WarehouseId, Document = document,
            ReceivedBy = actor.User.Id, ReceivedAt = Now, Note = note
        };
        foreach (var quantity in quantities)
        {
            var line = lines[quantity.ProductId];
            var stock = await db.Stocks.FindAsync([line.ProductId, order.WarehouseId], stop);
            if (stock is null)
            {
                var product = await db.Products.SingleAsync(x => x.Id == line.ProductId, stop);
                var warehouse = await db.Set<InventoryLocation>().SingleAsync(x => x.Id == order.WarehouseId, stop);
                stock = new InventoryStock(product, warehouse, 0, 0);
                db.Add(stock);
            }
            if ((long)stock.OnHand + quantity.Quantity > int.MaxValue) throw StaffFailure.Conflict("Miktar stok sınırını aşıyor.");
            var movement = StockMovement.ReceivePurchase(stock, quantity.Quantity,
                $"purchase:{order.Id}:{line.ProductId}:{document}", actor.User.Id, receipt.ReceivedAt, document);
            receipt.Lines.Add(new PurchaseReceiptLine
            {
                OrderId = order.Id, OrderLineId = line.Id, Quantity = quantity.Quantity,
                UnitCostKurus = line.UnitCostKurus, Movement = movement
            });
            line.Receive(quantity.Quantity);
        }
        db.Add(receipt);
        return receipt;
    }

    private static void NeedReason(string? note)
    {
        if (note is null) throw StaffFailure.Invalid("Bu işlem için gerekçe zorunludur.");
    }
}
