using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Sales;

internal sealed partial class SalesService
{
    private static int[] Scope(StaffActor actor, string permission) =>
        actor.Profile.Permissions.Contains(permission) ? actor.Scope(permission) : [];
    private static bool At(StaffActor actor, string permission, int location) => Scope(actor, permission).Contains(location);

    private static int[] Sites(StaffActor actor)
    {
        var permitted = Scope(actor, SalesPermissions.Sell).Concat(Scope(actor, SalesPermissions.Checkout))
            .Concat(Scope(actor, SalesPermissions.Review)).ToHashSet();
        return actor.Profile.Locations.Where(l => l.Kind == (int)LocationKind.Department && (actor.IsOwner || permitted.Contains(l.Id)))
            .Select(l => l.Id).ToArray();
    }

    private static void DemandSales(StaffActor actor)
    {
        if (Sites(actor).Length == 0) throw StaffFailure.Denied();
    }

    private static void Demand(StaffActor actor, string permission, int location)
    {
        if (!At(actor, permission, location)) throw StaffFailure.Denied();
    }

    private static bool Owns(StaffActor actor, SaleOrder order) =>
        order.SellerId == actor.User.Id && At(actor, SalesPermissions.Sell, order.LocationId);

    private static IQueryable<SaleOrder> VisibleOrders(StaffActor actor, IQueryable<SaleOrder> orders)
    {
        if (actor.IsOwner) return orders;
        var seller = Scope(actor, SalesPermissions.Sell);
        var cashier = Scope(actor, SalesPermissions.Checkout);
        var review = Scope(actor, SalesPermissions.Review);
        return orders.Where(o => seller.Contains(o.LocationId) && o.SellerId == actor.User.Id ||
            o.Status != CheckoutState.Draft && (cashier.Contains(o.LocationId) || review.Contains(o.LocationId)));
    }

    private static bool OrderScope(StaffActor actor, SaleOrder order, SalesAction action) => action switch
    {
        SalesAction.Edit or SalesAction.Send => Owns(actor, order),
        SalesAction.Confirm or SalesAction.Reject => At(actor, SalesPermissions.Checkout, order.LocationId),
        SalesAction.Cancel => actor.IsOwner || Owns(actor, order),
        _ => false
    };

    private static SalesAction[] OrderActions(StaffActor actor, SaleOrder order)
    {
        var candidates = order.Status switch
        {
            CheckoutState.Draft or CheckoutState.NeedsReview => new[] { SalesAction.Edit, SalesAction.Send, SalesAction.Cancel },
            CheckoutState.Queued => [SalesAction.Confirm, SalesAction.Reject, SalesAction.Cancel],
            _ => []
        };
        return candidates.Where(action => OrderScope(actor, order, action)).ToArray();
    }

    private static IQueryable<RegisterSale> VisibleSales(StaffActor actor, IQueryable<RegisterSale> sales)
    {
        if (actor.IsOwner) return sales;
        var cashier = Scope(actor, SalesPermissions.Checkout);
        var review = Scope(actor, SalesPermissions.Review);
        return sales.Where(s => cashier.Contains(s.Order.LocationId) || review.Contains(s.Order.LocationId));
    }

    private static bool ReturnScope(StaffActor actor, int location, SalesAction action) => action switch
    {
        SalesAction.OpenReturn => At(actor, SalesPermissions.Checkout, location),
        SalesAction.RecommendReturn => At(actor, SalesPermissions.Review, location),
        SalesAction.ApproveReturn or SalesAction.RejectReturn => actor.IsOwner && At(actor, SalesPermissions.DecideReturn, location),
        _ => false
    };

    private static SalesAction[] ReturnActions(StaffActor actor, int location, RefundState state) =>
        state != RefundState.Pending ? [] : new[] { SalesAction.RecommendReturn, SalesAction.ApproveReturn, SalesAction.RejectReturn }
            .Where(action => ReturnScope(actor, location, action)).ToArray();
}
