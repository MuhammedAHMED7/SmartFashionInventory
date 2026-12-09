using SmartFashionInventory.Entities;

namespace SmartFashionInventory.Services;

public sealed record CategoryOption(int Id, string Ad);

public sealed record ProductGridRow(
    int Id,
    string Kategori,
    string UrunAdi,
    string Marka,
    string Beden,
    string Renk,
    decimal SatisFiyati,
    int MevcutStok,
    int KritikStokEsigi);

public sealed record InventorySummary(int TotalProducts, int TotalStock, int CriticalProducts);

public sealed record StockMovementGridRow(
    int Id,
    string UrunAdi,
    string Kategori,
    string HareketTipi,
    int Miktar,
    DateTime IslemTarihi,
    string Aciklama);

public sealed record AddStockRequest(
    int? ProductId,
    string Ad,
    string Marka,
    int KategoriId,
    string Beden,
    string Renk,
    decimal AlisFiyati,
    decimal SatisFiyati,
    int Miktar,
    int KritikStokEsigi);

public interface IInventoryService
{
    Task<Seller?> AuthenticateAsync(string kullaniciAdi, string sifre, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryOption>> GetCategoriesAsync(CancellationToken cancellationToken = default);

    Task<InventorySummary> GetInventorySummaryAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StockMovementGridRow>> GetStockMovementsAsync(
        string? movementType,
        string? searchText,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductGridRow>> GetProductsAsync(
        string? categoryName,
        string? searchText,
        bool onlyCriticalStock,
        CancellationToken cancellationToken = default);

    Task AddStockAsync(AddStockRequest request, CancellationToken cancellationToken = default);

    Task RemoveStockAsync(int productId, int miktar, string? aciklama, CancellationToken cancellationToken = default);
}
