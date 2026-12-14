namespace SmartFashionInventory.Contracts;

public static class PurchasePermissions
{
    public const string Manage = "purchases.manage";
    public const string Review = "purchases.review";
    public const string Receive = "purchases.receive";
    public const string Decide = "purchases.decide";
}

public enum PurchaseStatus { Draft = 1, Pending, Approved, Rejected, Ordered, PartlyReceived, Completed, Cancelled }
public enum PurchaseAction { Create = 1, Edit, Submit, Recommend, Approve, Reject, Order, Receive, ReportDifference, Cancel }

public sealed record SupplierRow(int Id, string Code, string Company, string? Contact, string? Phone, string? Email, bool Active);
public sealed record SupplierDetail(SupplierRow Supplier, string? Address, string? TaxNumber, string? TaxOffice, string? Note,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, uint Version);
public sealed record SaveSupplier(uint? ExpectedVersion, string Code, string Company, string? Contact, string? Phone, string? Email,
    string? Address, string? TaxNumber, string? TaxOffice, string? Note, bool Active);

public sealed record PurchaseOptions(WorkLocation[] Warehouses);
public sealed record PurchaseProduct(int ProductId, string Sku, string Name);
public sealed record PurchaseOrderInputLine(int ProductId, int Quantity, long UnitCostKurus);
public sealed record SavePurchaseOrder(uint? ExpectedVersion, int SupplierId, int WarehouseId, DateOnly OrderDate, DateOnly? ExpectedDate,
    string? Note, PurchaseOrderInputLine[] Lines);
public sealed record PurchaseQuantity(int ProductId, int Quantity);
public sealed record PurchaseOrderCommand(uint ExpectedVersion, string? Note = null, string? Document = null,
    PurchaseQuantity[]? Lines = null, bool? RecommendApproval = null);
public sealed record PurchaseOrderRow(int Id, string Number, int SupplierId, string Supplier, int WarehouseId, string Warehouse,
    DateOnly OrderDate, DateOnly? ExpectedDate, PurchaseStatus Status, long OrderedTotalKurus, long ApprovedTotalKurus, int Remaining);
public sealed record PurchaseOrderItem(int ProductId, string Sku, string Name, int Requested, int Approved, int Received,
    int Cancelled, int Remaining, long UnitCostKurus, long OrderedTotalKurus, long ApprovedTotalKurus);
public sealed record PurchaseReceiptItem(int ProductId, string Sku, int Quantity, long UnitCostKurus, int MovementId, int? CorrectionMovementId);
public sealed record PurchaseReceiptRow(int Id, string Document, string Employee, DateTimeOffset ReceivedAt, string? Note,
    long TotalKurus, PurchaseReceiptItem[] Items);
public sealed record PurchaseHistory(PurchaseAction Action, PurchaseStatus Status, string Employee, DateTimeOffset At, string? Note, bool? RecommendedApproval,
    string? Document, PurchaseQuantity[] Differences);
public sealed record PurchaseOrderDetail(PurchaseOrderRow Order, uint Version, string CreatedBy, string? ApprovedBy,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string? Note, PurchaseOrderItem[] Items, PurchaseReceiptRow[] Receipts,
    PurchaseHistory[] History, PurchaseAction[] Actions);
public sealed record PurchaseResult(int Id, string Number, int EventId, PurchaseStatus Status, uint Version, int? ReceiptId);
