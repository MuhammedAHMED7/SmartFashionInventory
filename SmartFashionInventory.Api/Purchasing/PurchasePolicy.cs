using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Purchasing;

internal sealed partial class PurchasingService
{
    private static int[] Scope(StaffActor actor, string permission) =>
        actor.Profile.Permissions.Contains(permission) ? actor.Scope(permission) : [];

    private static bool At(StaffActor actor, string permission, int warehouse) => Scope(actor, permission).Contains(warehouse);

    private static void DemandBuyer(StaffActor actor)
    {
        if (!actor.IsOwner && !actor.Profile.Locations.Any(x => x.Kind == (int)LocationKind.Warehouse &&
            At(actor, PurchasePermissions.Manage, x.Id))) throw StaffFailure.Denied();
    }

    private static void DemandPurchaseUser(StaffActor actor)
    {
        if (!actor.IsOwner && PurchaseSites(actor).Length == 0) throw StaffFailure.Denied();
    }

    private static int[] PurchaseSites(StaffActor actor) => actor.Profile.Locations
        .Where(x => x.Kind == (int)LocationKind.Warehouse &&
            (At(actor, PurchasePermissions.Manage, x.Id) || At(actor, PurchasePermissions.Review, x.Id) ||
             At(actor, PurchasePermissions.Receive, x.Id))).Select(x => x.Id).ToArray();

    private IQueryable<PurchaseOrder> Visible(StaffActor actor, IQueryable<PurchaseOrder> orders)
    {
        if (actor.IsOwner) return orders;
        var buyer = Scope(actor, PurchasePermissions.Manage);
        var reviewer = Scope(actor, PurchasePermissions.Review);
        var depot = Scope(actor, PurchasePermissions.Receive);
        return orders.Where(o =>
            (buyer.Contains(o.WarehouseId) && (o.Status != PurchaseState.Draft || o.CreatedBy == actor.User.Id)) ||
            (reviewer.Contains(o.WarehouseId) && o.Status != PurchaseState.Draft) ||
            (depot.Contains(o.WarehouseId) && (o.Status == PurchaseState.Approved || o.Status == PurchaseState.Ordered ||
                o.Status == PurchaseState.PartlyReceived || o.Status == PurchaseState.Completed ||
                o.Status == PurchaseState.Cancelled && o.ApprovedBy != null)));
    }

    private static bool CanAct(StaffActor actor, PurchaseOrder order, PurchaseAction action)
    {
        var buyer = At(actor, PurchasePermissions.Manage, order.WarehouseId);
        var author = buyer && (actor.IsOwner || order.CreatedBy == actor.User.Id);
        var manager = actor.IsOwner && At(actor, PurchasePermissions.Decide, order.WarehouseId);
        return action switch
        {
            PurchaseAction.Edit or PurchaseAction.Submit => author,
            PurchaseAction.Recommend => At(actor, PurchasePermissions.Review, order.WarehouseId),
            PurchaseAction.Approve or PurchaseAction.Reject => manager,
            PurchaseAction.Order => buyer,
            PurchaseAction.Receive or PurchaseAction.ReportDifference => At(actor, PurchasePermissions.Receive, order.WarehouseId),
            PurchaseAction.Cancel => manager || (author && order.Status == PurchaseState.Draft),
            _ => false
        };
    }

    private static PurchaseAction[] Actions(StaffActor actor, PurchaseOrder order)
    {
        var allowed = order.Status switch
        {
            PurchaseState.Draft => new[] { PurchaseAction.Edit, PurchaseAction.Submit, PurchaseAction.Cancel },
            PurchaseState.Pending => [PurchaseAction.Recommend, PurchaseAction.Approve, PurchaseAction.Reject, PurchaseAction.Cancel],
            PurchaseState.Approved => [PurchaseAction.Order, PurchaseAction.Cancel],
            PurchaseState.Ordered or PurchaseState.PartlyReceived => [PurchaseAction.Receive, PurchaseAction.ReportDifference, PurchaseAction.Cancel],
            _ => []
        };
        return allowed.Where(action => CanAct(actor, order, action)).ToArray();
    }
}
