namespace SmartFashionInventory.Core.Domain;

public enum StockRequestState
{
    Draft = 1, Pending, Approved, PartlyApproved, Rejected, Preparing, PartlyShipped, Shipped, PartlyReceived, Completed, Cancelled
}

public enum StockWorkflowAction
{
    Create = 1, Submit, Decide, Prepare, Ship, Receive, Cancel, ReportDifference, ReturnToSource, WriteOff, Recommend
}

public sealed class StockRequest : Entity
{
    public required string Number { get; init; }
    public int FromLocationId { get; init; }
    public int ToLocationId { get; init; }
    public int RequestedBy { get; init; }
    public string? Note { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public StockRequestState Status { get; private set; } = StockRequestState.Draft;
    public uint Version { get; private set; }
    public List<StockRequestLine> Lines { get; } = [];

    public void Touch(DateTimeOffset now) => UpdatedAt = now;

    public void Advance(StockWorkflowAction action)
    {
        Status = action switch
        {
            StockWorkflowAction.Submit => StockRequestState.Pending,
            StockWorkflowAction.Decide when Lines.All(l => l.Approved == 0) => StockRequestState.Rejected,
            StockWorkflowAction.Decide when Lines.Any(l => l.Approved < l.Requested) => StockRequestState.PartlyApproved,
            StockWorkflowAction.Decide => StockRequestState.Approved,
            StockWorkflowAction.Prepare => StockRequestState.Preparing,
            StockWorkflowAction.Cancel when Lines.All(l => l.Shipped == 0) => StockRequestState.Cancelled,
            StockWorkflowAction.Ship or StockWorkflowAction.Receive or StockWorkflowAction.Cancel or StockWorkflowAction.ReturnToSource or StockWorkflowAction.WriteOff
                when Lines.All(l => l.Reserved == 0 && l.InTransit == 0) => StockRequestState.Completed,
            StockWorkflowAction.Ship or StockWorkflowAction.Receive or StockWorkflowAction.Cancel or StockWorkflowAction.ReturnToSource or StockWorkflowAction.WriteOff
                when Lines.Any(l => l.Received + l.Settled > 0) => StockRequestState.PartlyReceived,
            StockWorkflowAction.Ship or StockWorkflowAction.Cancel when Lines.Any(l => l.Reserved > 0) => StockRequestState.PartlyShipped,
            StockWorkflowAction.Ship or StockWorkflowAction.Cancel => StockRequestState.Shipped,
            _ => Status
        };
    }
}

public sealed class StockRequestLine : Entity
{
    public int RequestId { get; init; }
    public int ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public int Requested { get; init; }
    public int Approved { get; private set; }
    public int Shipped { get; private set; }
    public int Received { get; private set; }
    public int Cancelled { get; private set; }
    public int Returned { get; private set; }
    public int WrittenOff { get; private set; }
    public int Reserved => Approved - Shipped - Cancelled;
    public int Settled => Returned + WrittenOff;
    public int InTransit => Shipped - Received - Settled;

    public void Approve(int quantity) => Approved = quantity;
    public void Dispatch(int quantity) => Shipped += quantity;
    public void CancelReservation() => Cancelled += Reserved;
    public void Receive(int quantity) => Received += quantity;
    public void Resolve(int quantity, bool returned)
    {
        if (returned) Returned += quantity;
        else WrittenOff += quantity;
    }
}

public sealed class StockTransfer : Entity
{
    public int RequestId { get; init; }
    public int? ShipmentId { get; init; }
    public StockWorkflowAction Kind { get; init; }
    public required string Reference { get; init; }
    public int ActorId { get; init; }
    public DateTimeOffset At { get; init; }
    public string? Note { get; init; }
    public List<StockTransferLine> Lines { get; } = [];
}

public sealed class StockTransferLine : Entity
{
    public int StockTransferId { get; init; }
    public int RequestLineId { get; init; }
    public int? ShipmentLineId { get; init; }
    public int Quantity { get; init; }
    public int Received { get; private set; }
    public int Settled { get; private set; }
    public int Reported { get; private set; }
    public int InTransit => Quantity - Received - Settled;

    public void Report(int quantity) => Reported += quantity;
    public void Receive(int quantity)
    {
        Received += quantity;
        Reported = Math.Max(0, Reported - quantity);
    }

    public void Resolve(int quantity)
    {
        Settled += quantity;
        Reported -= quantity;
    }
}

public sealed class StockRequestEvent : Entity
{
    public int RequestId { get; init; }
    public int ActorId { get; init; }
    public Guid Key { get; init; }
    public StockWorkflowAction Action { get; init; }
    public StockRequestState Status { get; init; }
    public required string Fingerprint { get; init; }
    public string? Note { get; init; }
    public DateTimeOffset At { get; init; }
    public required string Result { get; set; }
}
