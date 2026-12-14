using System.Linq.Expressions;
using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Operations;

internal static class NoticePolicy
{
    internal static int[] Scope(StaffActor actor, string permission) =>
        actor.Profile.Permissions.Contains(permission) ? actor.Scope(permission) : [];

    internal static Expression<Func<Notice, bool>> Visible(StaffActor actor)
    {
        if (actor.IsOwner) return _ => true;
        var user = actor.User.Id;
        var assigned = actor.Profile.Locations.Select(x => (int?)x.Id).ToArray();
        var staff = Scope(actor, StaffPermissions.Review).Select(x => (int?)x).ToArray();
        var inventory = Scope(actor, InventoryPermissions.InventoryRead).Select(x => (int?)x).ToArray();
        var supervisors = actor.Profile.Role.Id is 2 or 3 or 6;
        var transferRequest = Scope(actor, TransferPermissions.Request).Select(x => (int?)x).ToArray();
        var transferWarehouse = Scope(actor, TransferPermissions.Warehouse).Select(x => (int?)x).ToArray();
        var transferReview = Scope(actor, TransferPermissions.Review).Select(x => (int?)x).ToArray();
        var buyer = Scope(actor, PurchasePermissions.Manage).Select(x => (int?)x).ToArray();
        var purchaseReview = Scope(actor, PurchasePermissions.Review).Select(x => (int?)x).ToArray();
        var purchaseReceive = Scope(actor, PurchasePermissions.Receive).Select(x => (int?)x).ToArray();
        var seller = Scope(actor, SalesPermissions.Sell).Select(x => (int?)x).ToArray();
        var cashier = Scope(actor, SalesPermissions.Checkout).Select(x => (int?)x).ToArray();
        var salesReview = Scope(actor, SalesPermissions.Review).Select(x => (int?)x).ToArray();
        return n =>
            n.Audience == NoticeAudience.Account && n.OwnerId == user ||
            n.Audience == NoticeAudience.Staff && staff.Contains(n.PrimarySite) ||
            n.Audience == NoticeAudience.Inventory &&
                (supervisors && inventory.Contains(n.PrimarySite) || n.OwnerId == user && assigned.Contains(n.PrimarySite)) ||
            n.Audience == NoticeAudience.TransferDraft && n.OwnerId == user && transferRequest.Contains(n.SecondarySite) ||
            n.Audience == NoticeAudience.Transfer && (transferRequest.Contains(n.SecondarySite) ||
                transferWarehouse.Contains(n.PrimarySite) || transferReview.Contains(n.SecondarySite) || transferReview.Contains(n.PrimarySite)) ||
            n.Audience == NoticeAudience.PurchaseReview && (buyer.Contains(n.PrimarySite) || purchaseReview.Contains(n.PrimarySite)) ||
            n.Audience == NoticeAudience.Purchase && (buyer.Contains(n.PrimarySite) || purchaseReview.Contains(n.PrimarySite) ||
                purchaseReceive.Contains(n.PrimarySite)) ||
            n.Audience == NoticeAudience.Sale && (n.OwnerId == user && seller.Contains(n.PrimarySite) ||
                cashier.Contains(n.PrimarySite) || salesReview.Contains(n.PrimarySite)) ||
            n.Audience == NoticeAudience.Refund && (cashier.Contains(n.PrimarySite) || salesReview.Contains(n.PrimarySite));
    }

    internal static string SessionScope(StaffActor actor) => string.Join('|', actor.Profile.Role.Id,
        string.Join(',', actor.Profile.Locations.Select(x => x.Id).Order()), string.Join(',', actor.BasePermissions.Order()),
        string.Join(',', actor.Delegations.OrderBy(x => x.Code).ThenBy(x => x.LocationId).Select(x => x.Code + "/" + x.LocationId)));
}
