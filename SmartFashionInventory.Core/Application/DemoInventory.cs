using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Core.Application;

public sealed record DemoInventory(
    IReadOnlyList<InventoryStock> Stocks,
    IReadOnlyList<StockMovement> Movements,
    AuditLog AuditEntry)
{
    public const string Reference = "phase02-demo-v1";

    public static DemoInventory Create()
    {
        var depot = new InventoryLocation { Code = "MERKEZ", Name = "Merkez Depo", Kind = LocationKind.Warehouse };
        var stocks = new List<InventoryStock>();
        var movements = new List<StockMovement>();
        var now = DateTimeOffset.UtcNow;
        var brands = new[] { "Kuzey", "Atlas", "Mavi İz", "Vadi" };
        var sizes = new[] { "XS", "S", "M", "L", "XL", "XXL" };
        var colors = new[] { "Siyah", "Bordo", "Bej", "Lacivert" };
        var models = new[] { "Tişört", "Gömlek", "Pantolon", "Kazak", "Ceket", "Mont" };
        var departments = new[] { ("E", "Erkek"), ("K", "Kadın"), ("C", "Çocuk") };

        foreach (var (code, name) in departments)
        {
            var department = new Department { Code = code, Name = name };
            var location = new InventoryLocation
            {
                Code = code + "-REYON", Name = name + " Reyonu", Kind = LocationKind.Department, Department = department
            };
            var category = new Category { Name = name };
            for (var i = 0; i < 12; i++)
            {
                var sku = FormattableString.Invariant($"DEMO-{code}-{i + 1:00}");
                var product = new Product
                {
                    Sku = sku, Name = name + " " + models[i % models.Length],
                    Brand = brands[i % brands.Length], Size = sizes[i % sizes.Length], Color = colors[(i + i / 4) % colors.Length],
                    Category = category, PurchasePriceKurus = 12_500 + i * 1100, SalePriceKurus = 19_900 + i * 1700
                };
                var warehouseStock = new InventoryStock(product, depot, 15 + i, 5);
                var departmentStock = new InventoryStock(product, location, i, 3);
                stocks.Add(warehouseStock);
                stocks.Add(departmentStock);
                movements.Add(new StockMovement(warehouseStock, $"{Reference}:{sku}:{depot.Code}", now));
                movements.Add(new StockMovement(departmentStock, $"{Reference}:{sku}:{location.Code}", now));
            }
        }

        return new DemoInventory(stocks, movements,
            new AuditLog { Action = "development-inventory-seeded", Reference = Reference, OccurredAt = now });
    }
}
