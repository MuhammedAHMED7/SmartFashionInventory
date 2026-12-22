namespace SmartFashionInventory.Contracts;

public static class InventoryPermissions
{
    public const string CatalogRead = "catalog.read";
    public const string InventoryRead = "inventory.read";
    public const string Propose = "inventory.propose";
    public const string ManageCatalog = "catalog.manage";
    public const string Approve = "inventory.approve";
}

public sealed record PageResult<T>(T[] Items, int Total, int Page, int PageSize);
public sealed record CategorySummary(int CategoryId, int Models, string[] Types);
public sealed record CatalogChoice(int Id, string Kind, string Name, bool Active);
public sealed record SaveCatalogChoice(string Name, bool Active);
public sealed record CatalogOptions(CatalogChoice[] Categories, CatalogChoice[] Brands, CatalogChoice[] Sizes, CatalogChoice[] Colors, WorkLocation[] Locations);
public sealed record CatalogProduct(int Id, string StyleCode, string Sku, string Name, string? Barcode, int CategoryId, string Category,
    int? BrandId, string Brand, string ProductType, int? SizeId, string Size, int? ColorId, string Color, string? Description,
    long SalePriceKurus, bool Active, bool HasImage, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, uint Version, int? AvailableAtLocation = null,
    string? Location = null, bool? LowStock = null);
public sealed record CatalogCost(long Kurus);
public sealed record SaveCatalogProduct(string StyleCode, string Sku, string Name, string? Barcode, int CategoryId, int BrandId,
    string ProductType, int SizeId, int ColorId, string? Description, long SalePriceKurus, uint? ExpectedVersion, long? PurchasePriceKurus = null, byte[]? Image = null);
public sealed record SetCatalogStatus(bool Active, uint ExpectedVersion);
public sealed record ProductImagePayload(byte[] Png);
public sealed record StockModel(string StyleCode, string Product, int PhotoId, bool HasImage, long MinPrice, long MaxPrice,
    long Available, long OnHand, long Reserved, int SizeCount, int SizesInStock, int ColorCount, int ColorsInStock,
    int Locations, int Critical)
{
    public string Sizes => $"{SizesInStock} / {SizeCount}";
    public string Colors => $"{ColorsInStock} / {ColorCount}";
    public string State => Available <= 0 ? "Tükendi" : Critical > 0 ? $"{Critical} kritik" : "Stokta";
}
public sealed record StockRow(int ProductId, string Sku, string Product, int LocationId, string Location, int OnHand, int Reserved,
    int Available, int LowStockThreshold, bool LowStock, uint Version, string Size = "", string Color = "", long SalePriceKurus = 0, bool HasImage = false);
public sealed record StockMovementRow(int Id, int ProductId, string Sku, string Product, int LocationId, string Location, string Kind,
    int Delta, int Before, int After, int? ActorId, string? Actor, DateTimeOffset OccurredAt, string? Reason, string Reference,
    string? Document, int? OriginalMovementId);
public sealed record SaveStockThreshold(int Limit, uint ExpectedVersion);
public sealed record ProposeStockAdjustment(int ProductId, int LocationId, int Delta, string Reason, string? Document,
    int? OriginalMovementId, uint ExpectedVersion);
public sealed record DecideStockAdjustment(bool Approve, string Reason);
public sealed record StockAdjustmentRow(int Id, int ProductId, string Sku, string Product, int LocationId, string Location, int Delta,
    string Reason, string? Document, int? OriginalMovementId, uint ExpectedVersion, Guid RequestKey, int RequestedBy, DateTimeOffset RequestedAt,
    string Status, int? DecidedBy, DateTimeOffset? DecidedAt, string? DecisionReason, int? MovementId, int? ResultOnHand);
