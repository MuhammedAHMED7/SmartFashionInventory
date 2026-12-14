using SmartFashionInventory.Api.Identity;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Transfers;

internal sealed partial class StockRequestService
{
    private static bool Has(StaffActor actor, string permission) => actor.Profile.Permissions.Contains(permission);
    private static int[] ScopeOrEmpty(StaffActor actor, string permission) => Has(actor, permission) ? actor.Scope(permission) : [];
    private static int[] UserScopes(StaffActor actor) =>
        new[] { TransferPermissions.Request, TransferPermissions.Warehouse, TransferPermissions.Review }
            .SelectMany(p => ScopeOrEmpty(actor, p)).Distinct().ToArray();
    private static bool At(StaffActor actor, string permission, int location) => ScopeOrEmpty(actor, permission).Contains(location);
    private static bool Requester(StaffActor actor, StockRequest request) =>
        request.RequestedBy == actor.User.Id && At(actor, TransferPermissions.Request, request.ToLocationId);
    private static bool Reviewer(StaffActor actor, StockRequest request) => At(actor, TransferPermissions.Review, request.ToLocationId) ||
        At(actor, TransferPermissions.Review, request.FromLocationId);

    private static void DemandSite(StaffActor actor, string permission, int location)
    {
        if (!At(actor, permission, location)) throw StaffFailure.Denied();
    }

    private static void DemandTransferUser(StaffActor actor)
    {
        if (!actor.IsOwner && UserScopes(actor).Length == 0) throw StaffFailure.Denied();
    }

    private static void DemandRead(StaffActor actor, StockRequest request)
    {
        DemandTransferUser(actor);
        if (actor.IsOwner) return;
        if ((request.Status == StockRequestState.Draft && !Requester(actor, request)) ||
            !(At(actor, TransferPermissions.Request, request.ToLocationId) ||
              At(actor, TransferPermissions.Warehouse, request.FromLocationId) || Reviewer(actor, request)))
            throw StaffFailure.Missing();
    }

    private static bool CanAct(StaffActor actor, StockRequest request, TransferAction action)
    {
        var warehouse = At(actor, TransferPermissions.Warehouse, request.FromLocationId);
        var department = At(actor, TransferPermissions.Request, request.ToLocationId);
        return action switch
        {
            TransferAction.Submit => Requester(actor, request),
            TransferAction.Decide or TransferAction.Prepare or TransferAction.Ship => warehouse,
            TransferAction.Receive or TransferAction.ReportDifference => department,
            TransferAction.Cancel => warehouse || Requester(actor, request) || actor.IsOwner,
            TransferAction.ReturnToSource or TransferAction.WriteOff => actor.IsOwner && Has(actor, TransferPermissions.Resolve),
            TransferAction.Recommend => Reviewer(actor, request),
            _ => false
        };
    }

    private static void DemandActionScope(StaffActor actor, StockRequest request, TransferAction action)
    {
        if (!CanAct(actor, request, action)) throw StaffFailure.Denied();
    }

    private static TransferAction[] Actions(StaffActor actor, StockRequest request)
    {
        var early = request.Status is StockRequestState.Draft or StockRequestState.Pending;
        var reserved = request.Lines.Any(x => x.Reserved > 0);
        var inTransit = request.Lines.Any(x => x.InTransit > 0);
        var actions = new List<TransferAction>();
        if (request.Status == StockRequestState.Draft) actions.Add(TransferAction.Submit);
        if (request.Status == StockRequestState.Pending)
        {
            actions.Add(TransferAction.Decide);
            actions.Add(TransferAction.Recommend);
        }
        if (request.Status is StockRequestState.Approved or StockRequestState.PartlyApproved) actions.Add(TransferAction.Prepare);
        if (reserved) actions.Add(TransferAction.Ship);
        if (inTransit) actions.AddRange([TransferAction.Receive, TransferAction.ReportDifference, TransferAction.ReturnToSource, TransferAction.WriteOff]);
        if ((early && (Requester(actor, request) || actor.IsOwner)) ||
            (reserved && At(actor, TransferPermissions.Warehouse, request.FromLocationId)))
            actions.Add(TransferAction.Cancel);
        return actions.Where(action => CanAct(actor, request, action)).ToArray();
    }
}
