namespace SmartFashionInventory.Core.Domain;

public abstract class Entity
{
    public int Id { get; private set; }
}

public sealed class Category : Entity
{
    public required string Name { get; init; }
}

public sealed class Department : Entity
{
    public required string Code { get; init; }
    public required string Name { get; init; }
}

public enum LocationKind { Warehouse = 1, Department = 2 }

public sealed class InventoryLocation : Entity
{
    public required string Code { get; init; }
    public required string Name { get; init; }
    public LocationKind Kind { get; init; }
    public Department? Department { get; init; }
    public int? DepartmentId { get; private set; }
}

public sealed class Product : Entity
{
    public required string Sku { get; init; }
    public required string Name { get; init; }
    public required string Brand { get; init; }
    public required string Size { get; init; }
    public required string Color { get; init; }
    public required Category Category { get; init; }
    public int CategoryId { get; private set; }
    public long PurchasePriceKurus { get; init; }
    public long SalePriceKurus { get; init; }
    public bool IsActive { get; private set; } = true;
}

public sealed class InventoryStock
{
    // EF materializes the private state, while creation validates the opening balance.
    private InventoryStock() { }

    public InventoryStock(Product product, InventoryLocation location, int onHand, int lowStockThreshold)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(onHand);
        ArgumentOutOfRangeException.ThrowIfNegative(lowStockThreshold);
        Product = product;
        Location = location;
        OnHand = onHand;
        LowStockThreshold = lowStockThreshold;
    }

    public int ProductId { get; private set; }
    public int LocationId { get; private set; }
    public Product Product { get; private set; } = null!;
    public InventoryLocation Location { get; private set; } = null!;
    public int OnHand { get; private set; }
    public int Reserved { get; private set; }
    public int LowStockThreshold { get; private set; }
    public int Available => OnHand - Reserved;
}

public enum StockMovementKind { Opening = 1 }

public sealed class StockMovement : Entity
{
    private StockMovement() { }

    public StockMovement(InventoryStock stock, string reference, DateTimeOffset occurredAt)
    {
        Stock = stock;
        Reference = reference;
        OccurredAt = occurredAt;
        After = stock.OnHand;
        Delta = stock.OnHand;
    }

    public InventoryStock Stock { get; private set; } = null!;
    public int ProductId { get; private set; }
    public int LocationId { get; private set; }
    public string Reference { get; private set; } = string.Empty;
    public StockMovementKind Kind { get; private set; } = StockMovementKind.Opening;
    public int Before { get; private set; }
    public int Delta { get; private set; }
    public int After { get; private set; }
    public int? ActorUserId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
}

public sealed class AuditLog : Entity
{
    public int? ActorUserId { get; init; }
    public int? LocationId { get; init; }
    public required string Action { get; init; }
    public required string Reference { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
