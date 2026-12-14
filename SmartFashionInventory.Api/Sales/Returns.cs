using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Sales;

internal sealed partial class SalesService
{
    internal async Task<PageResult<SaleReturnRow>> ReturnsAsync(string hash, SalesQuery query, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        DemandSales(actor);
        var sales = VisibleSales(actor, db.Set<RegisterSale>().AsNoTracking());
        if (query.LocationId is int location)
        {
            if (!Sites(actor).Contains(location)) throw StaffFailure.Denied();
            sales = sales.Where(s => s.Order.LocationId == location);
        }

        var refunds = db.Set<SaleRefund>().AsNoTracking().Where(r => sales.Any(s => s.Id == r.SaleId));
        if (query.ReturnState is { } status) refunds = refunds.Where(r => r.Status == (RefundState)status);
        if (Clean(query.Q, 80) is { } term)
        {
            var code = term.ToUpperInvariant();
            refunds = refunds.Where(r => r.Number != null && r.Number.Contains(code) ||
                db.Set<SaleSlip>().Any(s => s.SaleId == r.SaleId && s.Number.Contains(code)));
        }
        var page = Page(query.Page);
        var total = await refunds.CountAsync(stop);
        var window = refunds.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id).Skip((page - 1) * PageSize).Take(PageSize);
        return new PageResult<SaleReturnRow>(await RefundRows(window).ToArrayAsync(stop), total, page, PageSize);
    }

    internal async Task<SaleReturnDetail> ReturnAsync(string hash, int id, CancellationToken stop)
    {
        var actor = await identity.InventoryActorAsync(hash, stop);
        var (refund, sale) = await FindRefundAsync(actor, id, stop);
        var row = await RefundRows(db.Set<SaleRefund>().AsNoTracking().Where(r => r.Id == id)).SingleAsync(stop);
        var items = await db.Set<SaleRefundLine>().AsNoTracking().Where(l => l.RefundId == id)
            .OrderBy(l => l.SaleLine.Sku).ThenBy(l => l.Condition)
            .Select(l => new SaleReturnItem(l.SaleLineId, l.SaleLine.Sku, l.SaleLine.Name, l.Quantity,
                (ReturnCondition)l.Condition, l.SaleLine.UnitKurus, l.SaleLine.UnitKurus * l.Quantity)).ToArrayAsync(stop);
        return new SaleReturnDetail(row, refund.Version, refund.Reason, items, await HistoryAsync(sale.OrderId, id, stop),
            ReturnActions(actor, sale.Order.LocationId, refund.Status));
    }

    internal Task<SaleResult> OpenReturnAsync(string hash, Guid key, int saleId, OpenSaleReturn input, CancellationToken stop)
    {
        var reason = Reason(input.Reason);
        if (input.Lines is null || input.Lines.Length is 0 or > 100 ||
            input.Lines.Any(l => l is null || l.SaleLineId < 1 || l.Quantity is < 1 or > 10000 ||
                l.Condition is not (ReturnCondition.Sellable or ReturnCondition.Damaged)) ||
            input.Lines.Select(l => (l.SaleLineId, l.Condition)).Distinct().Count() != input.Lines.Length)
            throw StaffFailure.Invalid("İade kalemlerini ve ürün durumunu kontrol edin.");
        var lines = input.Lines.OrderBy(l => l.SaleLineId).ThenBy(l => l.Condition).ToArray();
        var fingerprint = Fingerprint(SalesAction.OpenReturn, saleId, new OpenSaleReturn(lines, reason));
        return WriteAsync(hash, async actor =>
        {
            var sale = await FindSaleAsync(actor, saleId, stop);
            if (!ReturnScope(actor, sale.Order.LocationId, SalesAction.OpenReturn)) throw StaffFailure.Denied();
            if (await ReplayAsync(actor, key, fingerprint, stop) is { } previous) return previous;
            await CheckRefundQuantitiesAsync(sale, lines.Select(l => (l.SaleLineId, l.Quantity)), stop);
            var now = Now;
            var refund = new SaleRefund { SaleId = sale.Id, CreatedAt = now, Reason = reason, CreatedBy = actor.User.Id };
            refund.Reviewed(now);
            refund.Lines.AddRange(lines.Select(l => new SaleRefundLine
            {
                SaleId = sale.Id, SaleLineId = l.SaleLineId, Quantity = l.Quantity, Condition = (RefundCondition)l.Condition
            }));
            db.Add(refund);
            return await RecordAsync(actor, sale.Order, SalesAction.OpenReturn, key, fingerprint, reason, stop, sale, refund: refund);
        }, stop);
    }

    internal Task<SaleResult> DecideReturnAsync(string hash, Guid key, int id, SalesAction action, SaleCommand input, CancellationToken stop)
    {
        var reason = action == SalesAction.ApproveReturn ? Clean(input.Reason, 500) : Reason(input.Reason);
        if ((action == SalesAction.RecommendReturn) != input.RecommendApproval.HasValue)
            throw StaffFailure.Invalid("Öneri veya karar alanlarını kontrol edin.");
        var fingerprint = Fingerprint(action, id, input with { Reason = reason });
        return WriteAsync(hash, async actor =>
        {
            var (refund, sale) = await FindRefundAsync(actor, id, stop);
            if (!ReturnScope(actor, sale.Order.LocationId, action)) throw StaffFailure.Denied();
            if (await ReplayAsync(actor, key, fingerprint, stop) is { } previous) return previous;
            Version(refund.Version, input.ExpectedVersion);
            if (refund.Status != RefundState.Pending) throw Stale();

            if (action == SalesAction.RecommendReturn) refund.Reviewed(Now);
            else
            {
                var approve = action == SalesAction.ApproveReturn;
                if (approve) await ApproveReturnAsync(actor, refund, sale, stop);
                refund.Decide(approve, actor.User.Id, Now);
            }
            db.Entry(refund).Property(r => r.UpdatedAt).IsModified = true;
            return await RecordAsync(actor, sale.Order, action, key, fingerprint, reason, stop, sale,
                refund: refund, recommendation: input.RecommendApproval);
        }, stop);
    }

    private async Task ApproveReturnAsync(StaffActor actor, SaleRefund refund, RegisterSale sale, CancellationToken stop)
    {
        await CheckRefundQuantitiesAsync(sale, refund.Lines.Select(l => (l.SaleLineId, l.Quantity)), stop);
        var sold = sale.Lines.ToDictionary(l => l.Id);
        foreach (var item in refund.Lines.OrderBy(l => l.SaleLineId).ThenBy(l => l.Condition))
        {
            var line = sold[item.SaleLineId];
            var stock = await db.Stocks.FindAsync([line.ProductId, sale.Order.LocationId], stop) ?? throw StaffFailure.Missing();
            var sellable = item.Condition == RefundCondition.Sellable;
            if (sellable && (long)stock.OnHand + item.Quantity > int.MaxValue)
                throw StaffFailure.Conflict("İade miktarı stok sınırını aşıyor.");
            var movement = StockMovement.Retail(stock, sellable ? StockMovementKind.RetailReturn : StockMovementKind.DamagedReturn,
                item.Quantity, $"refund:{refund.Id}:{line.Id}:{(int)item.Condition}", actor.User.Id, Now, $"IA-{refund.Id:D10}");
            db.Add(movement);
            item.RecordMovement(movement);
        }
    }

    private async Task CheckRefundQuantitiesAsync(RegisterSale sale, IEnumerable<(int SaleLineId, int Quantity)> lines, CancellationToken stop)
    {
        var sold = sale.Lines.ToDictionary(l => l.Id);
        var refunded = await ReturnedAsync(sale.Id, stop);
        foreach (var group in lines.GroupBy(l => l.SaleLineId))
        {
            if (!sold.TryGetValue(group.Key, out var line)) throw StaffFailure.Invalid("Ürün özgün satışa ait değil.");
            if (group.Sum(l => l.Quantity) > line.Quantity - refunded.GetValueOrDefault(group.Key))
                throw StaffFailure.Conflict("İade miktarı iade edilebilir miktarı aşıyor.");
        }
    }

    private async Task<Dictionary<int, int>> ReturnedAsync(int sale, CancellationToken stop) =>
        await (from line in db.Set<SaleRefundLine>().AsNoTracking()
               join refund in db.Set<SaleRefund>() on line.RefundId equals refund.Id
               where line.SaleId == sale && refund.Status == RefundState.Approved
               group line by line.SaleLineId into g
               select new { Id = g.Key, Total = g.Sum(l => l.Quantity) })
            .ToDictionaryAsync(row => row.Id, row => row.Total, stop);

    private async Task<(SaleRefund Refund, RegisterSale Sale)> FindRefundAsync(StaffActor actor, int id, CancellationToken stop)
    {
        DemandSales(actor);
        var refund = await db.Set<SaleRefund>().Include(r => r.Lines).SingleOrDefaultAsync(r => r.Id == id, stop) ?? throw StaffFailure.Missing();
        return (refund, await FindSaleAsync(actor, refund.SaleId, stop));
    }

    private IQueryable<SaleReturnRow> RefundRows(IQueryable<SaleRefund> values) =>
        from refund in values
        join slip in db.Set<SaleSlip>() on refund.SaleId equals slip.SaleId
        join employee in db.Set<User>() on refund.CreatedBy equals employee.Id
        orderby refund.CreatedAt descending, refund.Id descending
        select new SaleReturnRow(refund.Id, refund.SaleId, slip.Number, refund.Number, slip.Location, employee.DisplayName,
            (ReturnStatus)refund.Status, refund.Lines.Sum(l => l.Quantity * l.SaleLine.UnitKurus), refund.CreatedAt);
}
