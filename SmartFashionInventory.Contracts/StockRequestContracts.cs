namespace SmartFashionInventory.Contracts;

public static class TransferPermissions
{
    public const string Request = "transfers.request";
    public const string Warehouse = "transfers.warehouse";
    public const string Review = "transfers.review";
    public const string Resolve = "transfers.resolve";
}

public enum TransferStatus
{
    Draft = 1, Pending, Approved, PartlyApproved, Rejected, Preparing, PartlyShipped, Shipped, PartlyReceived, Completed, Cancelled
}

public enum TransferAction
{
    Create = 1, Submit, Decide, Prepare, Ship, Receive, Cancel, ReportDifference, ReturnToSource, WriteOff, Recommend
}

public sealed record TransferQuantity(int ProductId, int Quantity);
public sealed record OpenStockRequest(int FromLocationId, int ToLocationId, string? Note, TransferQuantity[] Lines);
public sealed record StockRequestCommand(uint ExpectedVersion, string? Note = null, string? Reference = null,
    int? ShipmentId = null, TransferQuantity[]? Lines = null);
public sealed record TransferProduct(int ProductId, string Sku, string Name);
public sealed record TransferOptions(WorkLocation[] Warehouses, WorkLocation[] Departments);
public sealed record StockRequestRow(int Id, string Number, string RequestedBy, int FromLocationId, string Source,
    int ToLocationId, string Destination, TransferStatus Status, int Transit, DateTimeOffset UpdatedAt);
public sealed record StockRequestItem(int ProductId, string Sku, string Name, int Requested, int Approved,
    int Reserved, int Shipped, int Received, int Cancelled, int Returned, int WrittenOff, int Remaining, int InTransit);
public sealed record StockTransferItem(int ProductId, string Sku, int Quantity, int Received, int Settled, int ReportedDifference);
public sealed record StockTransferBatch(int Id, int? ShipmentId, TransferAction Kind, string Reference,
    string Employee, DateTimeOffset At, string? Note, StockTransferItem[] Items);
public sealed record StockRequestHistory(TransferAction Action, TransferStatus Status, string Employee, DateTimeOffset At, string? Note);
public sealed record StockRequestResult(int Id, string Number, int EventId, TransferStatus Status, uint Version);
public sealed record StockRequestDetail(StockRequestRow Request, uint Version, DateTimeOffset CreatedAt, string? Note,
    StockRequestItem[] Items, StockTransferBatch[] Batches, StockRequestHistory[] History, TransferAction[] Actions);
