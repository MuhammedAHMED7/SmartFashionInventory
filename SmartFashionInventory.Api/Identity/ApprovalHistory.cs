using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Identity;

internal sealed class ApprovalFilter
{
    [FromQuery] public int? Kind { get; init; }
    [FromQuery] public int? State { get; init; }
    [FromQuery] public DateOnly? From { get; init; }
    [FromQuery] public DateOnly? To { get; init; }
    [FromQuery] public string? Search { get; init; }
    [FromQuery] public int? Page { get; init; }
}

internal sealed partial class StaffIdentity
{
    // State 0 pending, 1 approved/accepted, 2 rejected. Use the original decision event even
    // when the order has since advanced to receipt, delivery or cancellation.
    private sealed class Decision
    {
        public int Kind { get; init; }
        public string Number { get; init; } = "";
        public int Applicant { get; init; }
        public int? Role { get; init; }
        public int? Site { get; init; }
        public DateTimeOffset Requested { get; init; }
        public DateTimeOffset? Decided { get; init; }
        public int? Reviewer { get; init; }
        public int State { get; init; }
        public string? Reason { get; init; }
    }

    internal async Task<PageResult<ApprovalRow>> ApprovalsAsync(string hash, ApprovalFilter filter, CancellationToken stop)
    {
        var actor = await InventoryActorAsync(hash, stop);
        actor.DemandOwner();
        const int size = 25;
        int page = filter.Page ?? 1;
        if (page is < 1 or > 1000000 || filter.Kind is < 0 or > 7 || filter.State is < 0 or > 2 ||
            filter.Search?.Length > 80 || filter.From > filter.To || filter.To == DateOnly.MaxValue || filter.From == DateOnly.MinValue)
            throw StaffFailure.Invalid("İşlem filtresini kontrol edin.");

        var decisions = DecisionLog();
        if (filter.Kind is int kind) decisions = decisions.Where(x => x.Kind == kind);
        if (filter.State is int state) decisions = decisions.Where(x => x.State == state);
        static DateTimeOffset Midnight(DateOnly d) =>
            TimeZoneInfo.ConvertTimeToUtc(d.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"));
        if (filter.From is DateOnly from) { var start = Midnight(from); decisions = decisions.Where(x => x.Requested >= start); }
        if (filter.To is DateOnly to) { var end = Midnight(to.AddDays(1)); decisions = decisions.Where(x => x.Requested < end); }

        var rows = from item in decisions
                   join user in _db.Set<User>() on item.Applicant equals user.Id
                   join approver in _db.Set<User>() on item.Reviewer equals approver.Id into byUser
                   from reviewer in byUser.DefaultIfEmpty()
                   join location in _db.Set<InventoryLocation>() on item.Site equals location.Id into bySite
                   from site in bySite.DefaultIfEmpty()
                   select new { item, user.DisplayName, Role = item.Role ?? user.RoleId, Reviewer = reviewer.DisplayName, Location = site.Name };
        if (filter.Search?.Trim() is { Length: > 0 } term)
        {
            var pattern = "%" + term.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
            rows = rows.Where(x => EF.Functions.ILike(x.item.Number, pattern, "!") || EF.Functions.ILike(x.DisplayName, pattern, "!")
                || EF.Functions.ILike(x.Reviewer, pattern, "!") || EF.Functions.ILike(x.Location, pattern, "!"));
        }
        var total = await rows.CountAsync(stop);
        var data = await rows.OrderByDescending(x => x.item.Requested).ThenBy(x => x.item.Kind).ThenBy(x => x.item.Number)
            .Skip((page - 1) * size).Take(size).ToArrayAsync(stop);
        return new(data.Select(x => new ApprovalRow(x.item.Number, ApprovalLabels.Kinds[x.item.Kind], x.DisplayName,
            x.Role is int role ? StaffRules.Role(role).Name : "Belirtilmedi", x.Location ?? "—", x.item.Requested,
            x.item.Decided, x.Reviewer, ApprovalLabels.States[x.item.State], x.item.Reason)).ToArray(), total, page, size);
    }

    private IQueryable<Decision> DecisionLog()
    {
        var accounts = _db.Set<EmployeeRequest>().Select(x => new Decision
        {
            Kind = 0, Number = "P-" + x.Id, Applicant = x.ApplicantUserId, Role = x.RequestedRoleId, Site = x.RequestedLocationId,
            Requested = x.RequestedAt, Decided = x.DecidedAt, Reviewer = x.DecidedByUserId,
            State = x.Status == EmployeeRequestStatus.Pending ? 0 : x.Status == EmployeeRequestStatus.Approved ? 1 : 2, Reason = x.DecisionReason
        });
        var sales = from x in _db.Set<SaleOrder>()
                    where x.Status == CheckoutState.Queued || x.Status == CheckoutState.NeedsReview ||
                        x.Status == CheckoutState.Completed || x.Status == CheckoutState.Rejected
                    from e in _db.Set<SalesEvent>().Where(e => e.OrderId == x.Id && e.RefundId == null &&
                        (x.Status == CheckoutState.Rejected && e.Action == (int)SalesAction.Reject ||
                         x.Status == CheckoutState.Completed && e.Action == (int)SalesAction.Confirm))
                        .OrderByDescending(e => e.Id).Take(1).DefaultIfEmpty()
                    select new Decision
                    {
                        Kind = 1, Number = x.Number, Applicant = x.SellerId, Role = null, Site = x.LocationId, Requested = x.CreatedAt,
                        Decided = e == null ? null : e.At, Reviewer = e == null ? null : e.ActorId,
                        State = x.Status == CheckoutState.Completed ? 1 : x.Status == CheckoutState.Rejected ? 2 : 0, Reason = e.Note
                    };
        var returns = from x in _db.Set<SaleRefund>()
                      join sale in _db.Set<RegisterSale>() on x.SaleId equals sale.Id
                      select new Decision
                      {
                          Kind = 2, Number = "İ-" + x.Id, Applicant = x.CreatedBy, Role = null, Site = sale.Order.LocationId,
                          Requested = x.CreatedAt, Decided = x.DecidedBy == null ? null : x.UpdatedAt, Reviewer = x.DecidedBy,
                          State = x.Status == RefundState.Pending ? 0 : x.Status == RefundState.Approved ? 1 : 2,
                          Reason = _db.Set<SalesEvent>().Where(e => e.RefundId == x.Id &&
                              (e.Action == (int)SalesAction.RejectReturn || e.Action == (int)SalesAction.ApproveReturn))
                              .OrderByDescending(e => e.Id).Select(e => e.Note).FirstOrDefault()
                      };
        var purchases = from x in _db.Set<PurchaseOrder>()
                        from e in _db.Set<PurchaseEvent>().Where(e => e.OrderId == x.Id &&
                            (e.Action == PurchaseEventKind.Approve || e.Action == PurchaseEventKind.Reject))
                            .OrderByDescending(e => e.Id).Take(1).DefaultIfEmpty()
                        where x.Status == PurchaseState.Pending || e != null
                        select new Decision
                        {
                            Kind = 3, Number = x.Number, Applicant = x.CreatedBy, Role = null, Site = x.WarehouseId, Requested = x.CreatedAt,
                            Decided = e == null ? null : e.At, Reviewer = e == null ? null : e.ActorId,
                            State = e == null ? 0 : e.Action == PurchaseEventKind.Reject ? 2 : 1, Reason = e.Note
                        };
        var adjustments = _db.Set<InventoryAdjustment>().Select(x => new Decision
        {
            Kind = 4, Number = "ST-" + x.Id, Applicant = x.RequestedBy, Role = null, Site = x.LocationId, Requested = x.RequestedAt,
            Decided = x.DecidedAt, Reviewer = x.DecidedBy, State = x.Status == AdjustmentState.Pending ? 0 :
                x.Status == AdjustmentState.Approved ? 1 : 2, Reason = x.DecisionReason
        });
        var transfers = from x in _db.Set<StockRequest>()
                        from e in _db.Set<StockRequestEvent>().Where(e => e.RequestId == x.Id && e.Action == StockWorkflowAction.Decide)
                            .OrderByDescending(e => e.Id).Take(1).DefaultIfEmpty()
                        where x.Status == StockRequestState.Pending || e != null
                        select new Decision
                        {
                            Kind = 5, Number = x.Number, Applicant = x.RequestedBy, Role = null, Site = x.ToLocationId, Requested = x.CreatedAt,
                            Decided = e == null ? null : e.At, Reviewer = e == null ? null : e.ActorId,
                            State = e == null ? 0 : e.Status == StockRequestState.Rejected ? 2 : 1, Reason = e.Note
                        };
        var receipts = from x in _db.Set<PurchaseReceipt>()
                       join order in _db.Set<PurchaseOrder>() on x.OrderId equals order.Id
                       select new Decision
                       {
                           Kind = 6, Number = x.Document + " · " + order.Number, Applicant = order.CreatedBy, Role = null, Site = x.WarehouseId,
                           Requested = order.CreatedAt, Decided = x.ReceivedAt, Reviewer = x.ReceivedBy, State = 1, Reason = x.Note
                       };
        var deliveries = from x in _db.Set<StockTransfer>()
                         join order in _db.Set<StockRequest>() on x.RequestId equals order.Id
                         where x.Kind == StockWorkflowAction.Receive
                         select new Decision
                         {
                             Kind = 7, Number = x.Reference + " · " + order.Number, Applicant = order.RequestedBy, Role = null, Site = order.ToLocationId,
                             Requested = order.CreatedAt, Decided = x.At, Reviewer = x.ActorId, State = 1, Reason = x.Note
                         };
        return accounts.Concat(sales).Concat(returns).Concat(purchases).Concat(adjustments).Concat(transfers).Concat(receipts).Concat(deliveries);
    }
}
