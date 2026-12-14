namespace SmartFashionInventory.Core.Domain;

public sealed class Supplier : Entity
{
    public required string Code { get; set; }
    public required string Company { get; set; }
    public required string CompanyKey { get; set; }
    public string? Contact { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? TaxNumber { get; set; }
    public string? TaxOffice { get; set; }
    public string? Note { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; set; }
    public uint Version { get; private set; }
}

public enum PurchaseState { Draft = 1, Pending, Approved, Rejected, Ordered, PartlyReceived, Completed, Cancelled }
public enum PurchaseEventKind { Create = 1, Edit, Submit, Recommend, Approve, Reject, Order, Receive, ReportDifference, Cancel }

public sealed class PurchaseOrder : Entity
{
    public required string Number { get; init; }
    public int SupplierId { get; private set; }
    public Supplier Supplier { get; private set; } = null!;
    public int WarehouseId { get; private set; }
    public InventoryLocation Warehouse { get; private set; } = null!;
    public int CreatedBy { get; init; }
    public int? ApprovedBy { get; private set; }
    public DateOnly OrderDate { get; private set; }
    public DateOnly? ExpectedDate { get; private set; }
    public string? Note { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public PurchaseState Status { get; private set; } = PurchaseState.Draft;
    public uint Version { get; private set; }
    public List<PurchaseOrderLine> Lines { get; } = [];

    public void SetDraft(int supplier, int warehouse, DateOnly orderDate, DateOnly? expectedDate, string? note)
    {
        if (Status != PurchaseState.Draft) throw new InvalidOperationException("Only drafts can be changed.");
        (SupplierId, WarehouseId, OrderDate, ExpectedDate, Note) = (supplier, warehouse, orderDate, expectedDate, note);
    }

    public void Record(PurchaseEventKind action, int actor, DateTimeOffset now)
    {
        (Status, ApprovedBy) = action switch
        {
            PurchaseEventKind.Submit => (PurchaseState.Pending, ApprovedBy),
            PurchaseEventKind.Approve => (PurchaseState.Approved, (int?)actor),
            PurchaseEventKind.Reject => (PurchaseState.Rejected, ApprovedBy),
            PurchaseEventKind.Order => (PurchaseState.Ordered, ApprovedBy),
            PurchaseEventKind.Receive when Lines.All(x => x.Remaining == 0) => (PurchaseState.Completed, ApprovedBy),
            PurchaseEventKind.Receive => (PurchaseState.PartlyReceived, ApprovedBy),
            PurchaseEventKind.Cancel => (PurchaseState.Cancelled, ApprovedBy),
            _ => (Status, ApprovedBy)
        };
        UpdatedAt = now;
    }
}

public sealed class PurchaseOrderLine : Entity
{
    public int OrderId { get; init; }
    public int ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public int Requested { get; private set; }
    public int Approved { get; private set; }
    public int Received { get; private set; }
    public int Cancelled { get; private set; }
    public long UnitCostKurus { get; private set; }
    public int Remaining => Approved - Received - Cancelled;

    public void SetDraft(int quantity, long cost) => (Requested, UnitCostKurus) = (quantity, cost);
    public void Approve(int quantity) => Approved = quantity;
    public void Receive(int quantity) => Received += quantity;
    public void CancelRemaining() => Cancelled += Remaining;
}

public sealed class PurchaseReceipt : Entity
{
    public int OrderId { get; init; }
    public int SupplierId { get; init; }
    public int WarehouseId { get; init; }
    public required string Document { get; init; }
    public int ReceivedBy { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
    public string? Note { get; init; }
    public List<PurchaseReceiptLine> Lines { get; } = [];
}

public sealed class PurchaseReceiptLine : Entity
{
    public int ReceiptId { get; init; }
    public int OrderId { get; init; }
    public int OrderLineId { get; init; }
    public int Quantity { get; init; }
    public long UnitCostKurus { get; init; }
    public StockMovement Movement { get; init; } = null!;
    public int MovementId { get; init; }
}

public sealed class PurchaseEvent : Entity
{
    public int OrderId { get; init; }
    public int ActorId { get; init; }
    public Guid Key { get; init; }
    public required string Fingerprint { get; init; }
    public PurchaseEventKind Action { get; init; }
    public PurchaseState Status { get; init; }
    public DateTimeOffset At { get; init; }
    public string? Note { get; init; }
    public bool? RecommendedApproval { get; init; }
    public string? Document { get; init; }
    public string? Differences { get; init; }
    public int? ReceiptId { get; init; }
    public required string Result { get; set; }
}
