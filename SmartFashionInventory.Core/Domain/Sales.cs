namespace SmartFashionInventory.Core.Domain;

public enum CheckoutState { Draft = 1, Queued, NeedsReview, Completed, Cancelled, Rejected }
public enum RefundState { Pending = 1, Approved, Rejected }
public enum RefundCondition { Sellable = 1, Damaged }

public sealed class SaleOrder : Entity
{
    public required string Number { get; init; }
    public int LocationId { get; init; }
    public InventoryLocation Location { get; init; } = null!;
    public int SellerId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public CheckoutState Status { get; private set; } = CheckoutState.Draft;
    public uint Version { get; private set; }
    public List<SaleOrderLine> Lines { get; } = [];

    public void MoveTo(CheckoutState status, DateTimeOffset at) => (Status, UpdatedAt) = (status, at);
}

public sealed class SaleOrderLine : Entity
{
    public int OrderId { get; init; }
    public int ProductId { get; init; }
    public Product Product { get; init; } = null!;
    public int Quantity { get; set; }
    public long QuotedKurus { get; private set; }
    public int QuotedOnHand { get; private set; }
    public int QuotedReserved { get; private set; }

    public void Quote(long cents, int onHand, int reserved) =>
        (QuotedKurus, QuotedOnHand, QuotedReserved) = (cents, onHand, reserved);
}

public sealed class RegisterSale : Entity
{
    public int OrderId { get; init; }
    public SaleOrder Order { get; init; } = null!;
    public int CashierId { get; init; }
    public DateTimeOffset At { get; init; }
    public long GrossKurus { get; init; }
    public List<RegisterSaleLine> Lines { get; } = [];
}

public sealed class RegisterSaleLine : Entity
{
    public int SaleId { get; init; }
    public int ProductId { get; init; }
    public required string Sku { get; init; }
    public required string Name { get; init; }
    public required string Size { get; init; }
    public required string Color { get; init; }
    public int Quantity { get; init; }
    public long UnitKurus { get; init; }
    public int MovementId { get; init; }
    public StockMovement Movement { get; init; } = null!;
}

public sealed class SaleSlip
{
    public int SaleId { get; init; }
    public required string Number { get; init; }
    public required string StoreName { get; init; }
    public required string Seller { get; init; }
    public required string Cashier { get; init; }
    public required string Location { get; init; }
}

public sealed class SaleRefund : Entity
{
    public int SaleId { get; init; }
    public int CreatedBy { get; init; }
    public required string Reason { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public RefundState Status { get; private set; } = RefundState.Pending;
    public int? DecidedBy { get; private set; }
    public string? Number { get; private set; }
    public uint Version { get; private set; }
    public List<SaleRefundLine> Lines { get; } = [];

    public void Reviewed(DateTimeOffset at) => UpdatedAt = at;

    public void Decide(bool approve, int actor, DateTimeOffset at)
    {
        Status = approve ? RefundState.Approved : RefundState.Rejected;
        DecidedBy = actor;
        UpdatedAt = at;
        if (approve) Number = $"IA-{Id:D10}";
    }
}

public sealed class SaleRefundLine : Entity
{
    public int RefundId { get; init; }
    public int SaleId { get; init; }
    public int SaleLineId { get; init; }
    public RegisterSaleLine SaleLine { get; init; } = null!;
    public int Quantity { get; init; }
    public RefundCondition Condition { get; init; }
    public int? MovementId { get; private set; }
    public StockMovement? Movement { get; private set; }

    public void RecordMovement(StockMovement movement) => Movement = movement;
}

public sealed class SalesEvent : Entity
{
    public int OrderId { get; init; }
    public int? RefundId { get; init; }
    public int ActorId { get; init; }
    public Guid Key { get; init; }
    public required string Fingerprint { get; init; }
    public int Action { get; init; }
    public DateTimeOffset At { get; init; }
    public string? Note { get; init; }
    public bool? Recommendation { get; init; }
    public required string Result { get; set; }
}
