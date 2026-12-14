using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Transfers;

internal sealed partial class StockRequestService
{
    private async Task ApplyAsync(StockRequest request, StaffActor actor, TransferAction action, string? note,
        string? reference, int? shipmentId, TransferQuantity[] quantities, CancellationToken stop)
    {
        var lines = request.Lines.ToDictionary(x => x.ProductId);
        if (quantities.Any(x => !lines.ContainsKey(x.ProductId)))
            throw StaffFailure.Invalid("Ürün bu talebe ait değil.");

        switch (action)
        {
            case TransferAction.Decide:
                if (reference is not null || shipmentId.HasValue) throw StaffFailure.Invalid("Onay için sevkiyat belgesi girilmez.");
                await DecideAsync(request, lines, quantities, note, stop);
                break;
            case TransferAction.Cancel:
            case TransferAction.Recommend:
            case TransferAction.Prepare:
            case TransferAction.Submit:
                if (quantities.Length != 0 || reference is not null || shipmentId.HasValue)
                    throw StaffFailure.Invalid("Bu işlem için ürün veya sevkiyat belgesi girilmez.");
                if (action is TransferAction.Cancel or TransferAction.Recommend) NeedNote(note);
                if (action == TransferAction.Cancel) await CancelAsync(request, stop);
                break;
            default:
                if (quantities.Length == 0 || reference is null)
                    throw StaffFailure.Invalid("Belge numarası, ürün ve miktar zorunludur.");
                if (action is TransferAction.ReportDifference or TransferAction.ReturnToSource or TransferAction.WriteOff)
                    NeedNote(note);
                await TransferAsync(request, actor, action, note, reference, shipmentId, lines, quantities, stop);
                break;
        }
    }

    private async Task DecideAsync(StockRequest request, Dictionary<int, StockRequestLine> lines,
        TransferQuantity[] quantities, string? note, CancellationToken stop)
    {
        if (quantities.Length == 0) throw StaffFailure.Invalid("Onaylanan miktarları girin. Ret için sıfır miktar kullanın.");
        var approved = quantities.ToDictionary(x => x.ProductId, x => x.Quantity);
        if (lines.Values.Any(x => approved.GetValueOrDefault(x.ProductId) < x.Requested)) NeedNote(note);
        foreach (var line in lines.Values.OrderBy(x => x.ProductId))
        {
            var count = approved.GetValueOrDefault(line.ProductId);
            if (count > line.Requested) throw StaffFailure.Invalid("Onaylanan miktar talebi aşamaz.");
            if (count > 0)
            {
                var stock = await FindStockAsync(line.ProductId, request.FromLocationId, stop);
                if (stock is null || stock.Available < count || !await db.Products.AnyAsync(p => p.Id == line.ProductId && p.IsActive, stop))
                    throw StaffFailure.Conflict("Depoda onay için yeterli kullanılabilir aktif ürün yok.");
                stock.ChangeReservation(count);
            }
            line.Approve(count);
        }
    }

    private async Task CancelAsync(StockRequest request, CancellationToken stop)
    {
        foreach (var line in request.Lines.Where(x => x.Reserved > 0).OrderBy(x => x.ProductId))
        {
            var stock = await RequireStockAsync(line.ProductId, request.FromLocationId, stop);
            if (stock.Reserved < line.Reserved) throw StaffFailure.Conflict("Talebin rezervasyonu eksik.");
            stock.ChangeReservation(-line.Reserved);
            line.CancelReservation();
        }
    }

    private async Task TransferAsync(StockRequest request, StaffActor actor, TransferAction action, string? note, string reference,
        int? shipmentId, Dictionary<int, StockRequestLine> lines, TransferQuantity[] quantities, CancellationToken stop)
    {
        var kind = (StockWorkflowAction)action;
        if (await db.Set<StockTransfer>().AnyAsync(x => x.RequestId == request.Id && x.Kind == kind && x.Reference == reference, stop))
            throw StaffFailure.Conflict("Belge numarası bu talepte daha önce kullanıldı.");

        Dictionary<int, StockTransferLine> shipmentLines = [];
        if (action == TransferAction.Ship)
        {
            if (shipmentId.HasValue) throw StaffFailure.Invalid("Yeni sevkiyat mevcut sevkiyata bağlanamaz.");
        }
        else
        {
            if (shipmentId is not int shipmentKey) throw StaffFailure.Invalid("Sevkiyat seçilmelidir.");
            var shipment = await db.Set<StockTransfer>().Include(x => x.Lines).SingleOrDefaultAsync(x => x.Id == shipmentKey &&
                x.RequestId == request.Id && x.Kind == StockWorkflowAction.Ship, stop) ?? throw StaffFailure.Missing();
            shipmentLines = shipment.Lines.ToDictionary(x => x.RequestLineId);
        }

        var batch = new StockTransfer { RequestId = request.Id, ShipmentId = shipmentId, Kind = kind,
            Reference = reference, ActorId = actor.User.Id, At = Now, Note = note };
        foreach (var quantity in quantities)
        {
            var line = lines[quantity.ProductId];
            if (action == TransferAction.Ship)
            {
                if (quantity.Quantity > line.Reserved) throw StaffFailure.Conflict("Sevk miktarı talebe ayrılan stoğu aşıyor.");
                await MoveAsync(request, batch, quantity, request.FromLocationId, StockMovementKind.TransferOut, stop);
                line.Dispatch(quantity.Quantity);
                batch.Lines.Add(new StockTransferLine { RequestLineId = line.Id, Quantity = quantity.Quantity });
                continue;
            }

            if (!shipmentLines.TryGetValue(line.Id, out var dispatch))
                throw StaffFailure.Invalid("Ürün seçilen sevkiyata ait değil.");
            if (quantity.Quantity > dispatch.InTransit) throw StaffFailure.Conflict("Miktar bu sevkiyatta yolda olan miktarı aşıyor.");
            await ReconcileAsync(request, batch, quantity, line, dispatch, stop);
            batch.Lines.Add(new StockTransferLine
            {
                RequestLineId = line.Id, ShipmentLineId = dispatch.Id, Quantity = quantity.Quantity
            });
        }
        db.Add(batch);
    }

    private async Task ReconcileAsync(StockRequest request, StockTransfer batch, TransferQuantity quantity, StockRequestLine line,
        StockTransferLine shipment, CancellationToken stop)
    {
        var count = quantity.Quantity;
        switch (batch.Kind)
        {
            case StockWorkflowAction.Receive:
                await MoveAsync(request, batch, quantity, request.ToLocationId, StockMovementKind.TransferIn, stop);
                shipment.Receive(count);
                line.Receive(count);
                break;
            case StockWorkflowAction.ReportDifference:
                if (count > shipment.InTransit - shipment.Reported) throw StaffFailure.Conflict("Fark miktarı bildirilebilir miktarı aşıyor.");
                shipment.Report(count);
                break;
            case StockWorkflowAction.ReturnToSource:
            case StockWorkflowAction.WriteOff:
                if (count > shipment.Reported) throw StaffFailure.Conflict("Yalnızca gerekçeli bildirilen fark çözülebilir.");
                var returned = batch.Kind == StockWorkflowAction.ReturnToSource;
                if (returned) await MoveAsync(request, batch, quantity, request.FromLocationId, StockMovementKind.TransferReturn, stop);
                shipment.Resolve(count);
                line.Resolve(count, returned);
                break;
        }
    }

    private async Task MoveAsync(StockRequest request, StockTransfer batch, TransferQuantity line, int site,
        StockMovementKind kind, CancellationToken stop)
    {
        var stock = await FindStockAsync(line.ProductId, site, stop);
        if (kind == StockMovementKind.TransferOut && (stock is null || line.Quantity > stock.Reserved || line.Quantity > stock.OnHand))
            throw StaffFailure.Conflict("Sevkiyat için rezervasyon eksik.");
        if (stock is null)
        {
            var product = await db.Products.SingleAsync(x => x.Id == line.ProductId, stop);
            var location = await db.Set<InventoryLocation>().SingleAsync(x => x.Id == site, stop);
            stock = new InventoryStock(product, location, 0, 0);
            db.Add(stock);
        }

        if (kind != StockMovementKind.TransferOut && (long)stock.OnHand + line.Quantity > int.MaxValue)
            throw StaffFailure.Conflict("Bu miktar stok sınırını aşıyor.");
        db.Add(StockMovement.Transfer(stock, kind, line.Quantity, $"transfer:{request.Id}:{(int)batch.Kind}:{line.ProductId}:{batch.Reference}",
            batch.ActorId, batch.At, batch.Reference));
    }

    private Task<InventoryStock?> FindStockAsync(int product, int site, CancellationToken stop) =>
        db.Stocks.FindAsync([product, site], stop).AsTask();

    private async Task<InventoryStock> RequireStockAsync(int product, int site, CancellationToken stop) =>
        await FindStockAsync(product, site, stop) ?? throw StaffFailure.Conflict("Rezervasyona ait stok bulunamadı.");

    private static void NeedNote(string? note)
    {
        if (note is null) throw StaffFailure.Invalid("Bu işlem için gerekçe zorunludur.");
    }
}
