namespace SmartFashionInventory.Core.Domain;

public abstract class Entity
{
    public int Id { get; private set; }
}

public sealed class Category : Entity
{
    public required string Name { get; set; }
    public string NameKey { get; set; } = "";
    public bool IsActive { get; set; } = true;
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
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public required string Brand { get; set; }
    public required string Size { get; set; }
    public required string Color { get; set; }
    public Category Category { get; set; } = null!;
    public int CategoryId { get; set; }
    public long PurchasePriceKurus { get; init; }
    public long SalePriceKurus { get; set; }
    public bool IsActive { get; private set; } = true;
    public string StyleCode { get; set; } = "";
    public string NameKey { get; set; } = "";
    public string? Barcode { get; set; }
    public string ProductType { get; set; } = "";
    public string? Description { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public uint Version { get; private set; }
    public CatalogValue? BrandOption { get; set; }
    public CatalogValue? SizeOption { get; set; }
    public CatalogValue? ColorOption { get; set; }
    public int? BrandOptionId { get; set; }
    public int? SizeOptionId { get; set; }
    public int? ColorOptionId { get; set; }

    public void SetActivity(bool active, DateTimeOffset now) => (IsActive, UpdatedAt) = (active, now);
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

    public void SetThreshold(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        LowStockThreshold = limit;
    }

    public void ChangeReservation(int difference)
    {
        var reserved = checked(Reserved + difference);
        ArgumentOutOfRangeException.ThrowIfNegative(reserved);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reserved, OnHand);
        Reserved = reserved;
    }

    internal void Apply(int onHand)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(onHand, Reserved);
        OnHand = onHand;
    }
}

public enum StockMovementKind { Opening = 1, Adjustment = 2, Correction = 3, TransferOut = 4, TransferIn = 5, TransferReturn = 6, PurchaseReceipt = 7, RetailSale = 8, RetailReturn = 9, DamagedReturn = 10 }

public sealed class StockMovement : Entity
{
    private StockMovement() { }

    public static StockMovement Adjust(InventoryStock stock, int delta, string reference, int actor, DateTimeOffset now,
        string reason, string? document, int? originalId)
    {
        ArgumentOutOfRangeException.ThrowIfZero(delta);
        var before = stock.OnHand;
        var after = checked(before + delta);
        stock.Apply(after);
        return new StockMovement
        {
            Stock = stock, Before = before, After = after, Delta = delta, Reference = reference,
            Kind = originalId.HasValue ? StockMovementKind.Correction : StockMovementKind.Adjustment,
            ActorUserId = actor, OccurredAt = now, Reason = reason, Document = document, OriginalMovementId = originalId
        };
    }

    public static StockMovement Transfer(InventoryStock stock, StockMovementKind kind, int quantity, string reference,
        int actor, DateTimeOffset now, string document)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        var delta = kind switch
        {
            StockMovementKind.TransferOut => -quantity,
            StockMovementKind.TransferIn or StockMovementKind.TransferReturn => quantity,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        if (kind == StockMovementKind.TransferOut) stock.ChangeReservation(-quantity);
        var movement = Adjust(stock, delta, reference, actor, now, "Stok transferi", document, null);
        movement.Kind = kind;
        return movement;
    }

    public static StockMovement ReceivePurchase(InventoryStock stock, int quantity, string reference, int actor,
        DateTimeOffset now, string document)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        var movement = Adjust(stock, quantity, reference, actor, now, "Satın alma mal kabulü", document, null);
        movement.Kind = StockMovementKind.PurchaseReceipt;
        return movement;
    }

    public static StockMovement Retail(InventoryStock stock, StockMovementKind kind, int quantity, string reference,
        int actor, DateTimeOffset now, string document)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(quantity);
        if (kind == StockMovementKind.DamagedReturn)
            return new StockMovement
            {
                Stock = stock, Kind = kind, Reference = reference, ActorUserId = actor, OccurredAt = now,
                Before = stock.OnHand, After = stock.OnHand, Reason = "Hasarlı ürün ayrıldı", Document = document
            };
        var delta = kind switch
        {
            StockMovementKind.RetailSale => -quantity,
            StockMovementKind.RetailReturn => quantity,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var movement = Adjust(stock, delta, reference, actor, now,
            kind == StockMovementKind.RetailSale ? "Kasa satışı" : "Onaylı satış iadesi", document, null);
        movement.Kind = kind;
        return movement;
    }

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
    public string? Reason { get; private set; }
    public string? Document { get; private set; }
    public int? OriginalMovementId { get; private set; }
}

public sealed class AuditLog : Entity
{
    public int? ActorUserId { get; init; }
    public int? LocationId { get; init; }
    public required string Action { get; init; }
    public required string Reference { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
