using System.Globalization;
using System.Text;

namespace SmartFashionInventory.Core.Domain;

public enum CatalogKind { Brand = 1, Size = 2, Color = 3 }

public sealed class CatalogValue : Entity
{
    private CatalogValue() { }

    public CatalogValue(CatalogKind kind, string name)
    {
        Kind = kind;
        Set(name, true);
    }

    public CatalogKind Kind { get; private set; }
    public string Name { get; private set; } = "";
    public string NameKey { get; private set; } = "";
    public bool IsActive { get; private set; } = true;

    public void Set(string name, bool active) => (Name, NameKey, IsActive) = (name, CatalogText.Key(name), active);
}

public static class CatalogText
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    public static string Key(string value) => value.Trim().Normalize(NormalizationForm.FormKC).ToUpper(Turkish);
}

public sealed class ProductImage
{
    public int ProductId { get; init; }
    public byte[] Png { get; private set; } = [];
    public void Replace(byte[] png) => Png = png;
}

public enum AdjustmentState { Pending, Approved, Rejected }

public sealed class InventoryAdjustment : Entity
{
    public int ProductId { get; init; }
    public int LocationId { get; init; }
    public int Delta { get; init; }
    public required string Reason { get; init; }
    public string? Document { get; init; }
    public int? OriginalMovementId { get; init; }
    public long ExpectedVersion { get; init; }
    public Guid RequestKey { get; init; }
    public int RequestedBy { get; init; }
    public DateTimeOffset RequestedAt { get; init; }
    public AdjustmentState Status { get; private set; }
    public int? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public Guid? DecisionKey { get; private set; }
    public string? DecisionReason { get; private set; }
    public int? MovementId { get; private set; }
    public int? ResultOnHand { get; private set; }

    public void Decide(bool approve, int manager, DateTimeOffset at, Guid key, string reason, StockMovement? movement)
    {
        if (Status != AdjustmentState.Pending || approve != (movement is not null))
            throw new InvalidOperationException("An adjustment requires a single valid decision.");

        Status = approve ? AdjustmentState.Approved : AdjustmentState.Rejected;
        (DecidedBy, DecidedAt, DecisionKey, DecisionReason) = (manager, at, key, reason);
        (MovementId, ResultOnHand) = (movement?.Id, movement?.After);
    }
}
