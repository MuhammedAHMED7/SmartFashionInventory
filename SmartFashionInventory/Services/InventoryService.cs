using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Data;
using SmartFashionInventory.Entities;

namespace SmartFashionInventory.Services;

public sealed class InventoryService : IInventoryService
{
    private readonly AppDbContext _dbContext;

    public InventoryService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Seller?> AuthenticateAsync(
        string kullaniciAdi,
        string sifre,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(kullaniciAdi) || string.IsNullOrWhiteSpace(sifre))
        {
            throw new ArgumentException("Kullanıcı adı ve şifre boş bırakılamaz.");
        }

        var normalizedUsername = kullaniciAdi.Trim().ToLowerInvariant();
        return _dbContext.Sellers
            .AsNoTracking()
            .FirstOrDefaultAsync(
                seller => seller.KullaniciAdi.ToLower() == normalizedUsername && seller.Sifre == sifre,
                cancellationToken);
    }

    public async Task<IReadOnlyList<CategoryOption>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Categories
            .AsNoTracking()
            .OrderBy(category => category.Ad)
            .Select(category => new CategoryOption(category.Id, category.Ad))
            .ToListAsync(cancellationToken);
    }

    public async Task<InventorySummary> GetInventorySummaryAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Products
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new InventorySummary(
                group.Count(),
                group.Sum(product => product.StokAdedi),
                group.Count(product => product.StokAdedi <= product.KritikStokEsigi)))
            .FirstOrDefaultAsync(cancellationToken)
            ?? new InventorySummary(0, 0, 0);
    }

    public async Task<IReadOnlyList<StockMovementGridRow>> GetStockMovementsAsync(
        string? movementType,
        string? searchText,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.StockMovements
            .AsNoTracking()
            .Include(movement => movement.Product)
            .ThenInclude(product => product.Category)
            .AsQueryable();

        if (string.Equals(movementType, "Giriş", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(movement => movement.HareketTipi == HareketTipi.Giris);
        }
        else if (string.Equals(movementType, "Çıkış", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(movement => movement.HareketTipi == HareketTipi.Cikis);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var search = searchText.Trim().ToLower();
            query = query.Where(movement =>
                movement.Product.Ad.ToLower().Contains(search) ||
                movement.Product.Category.Ad.ToLower().Contains(search) ||
                (movement.Aciklama ?? string.Empty).ToLower().Contains(search));
        }

        var rows = await query
            .OrderByDescending(movement => movement.IslemTarihi)
            .Select(movement => new
            {
                movement.Id,
                UrunAdi = movement.Product.Ad,
                Kategori = movement.Product.Category.Ad,
                movement.HareketTipi,
                movement.Miktar,
                movement.IslemTarihi,
                Aciklama = movement.Aciklama ?? string.Empty
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new StockMovementGridRow(
                row.Id,
                row.UrunAdi,
                row.Kategori,
                row.HareketTipi == HareketTipi.Giris ? "Giriş" : "Çıkış",
                row.Miktar,
                row.IslemTarihi.ToLocalTime(),
                row.Aciklama))
            .ToList();
    }

    public async Task<IReadOnlyList<ProductGridRow>> GetProductsAsync(
        string? categoryName,
        string? searchText,
        bool onlyCriticalStock,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(categoryName) && !string.Equals(categoryName, "Tümü", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(product => product.Category.Ad == categoryName);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var search = searchText.Trim().ToLower();
            query = query.Where(product =>
                product.Ad.ToLower().Contains(search) ||
                product.Marka.ToLower().Contains(search) ||
                product.Beden.ToLower().Contains(search));
        }

        if (onlyCriticalStock)
        {
            query = query.Where(product => product.StokAdedi <= product.KritikStokEsigi);
        }

        return await query
            .OrderBy(product => product.Category.Ad)
            .ThenBy(product => product.Ad)
            .Select(product => new ProductGridRow(
                product.Id,
                product.Category.Ad,
                product.Ad,
                product.Marka,
                product.Beden,
                product.Renk,
                product.SatisFiyati,
                product.StokAdedi,
                product.KritikStokEsigi))
            .ToListAsync(cancellationToken);
    }

    public async Task AddStockAsync(AddStockRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Miktar <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request.Miktar), "Eklenecek miktar sıfırdan büyük olmalıdır.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        Product product;

        if (request.ProductId is int productId)
        {
            product = await _dbContext.Products.SingleOrDefaultAsync(productItem => productItem.Id == productId, cancellationToken)
                ?? throw new InventoryOperationException("Seçili ürün bulunamadı.");
        }
        else
        {
            ValidateNewProductRequest(request);

            product = await _dbContext.Products.SingleOrDefaultAsync(productItem =>
                productItem.Ad == request.Ad.Trim() &&
                productItem.Marka == request.Marka.Trim() &&
                productItem.KategoriId == request.KategoriId &&
                productItem.Beden == request.Beden.Trim() &&
                productItem.Renk == request.Renk.Trim(), cancellationToken)
                ?? new Product
                {
                    Ad = request.Ad,
                    Marka = request.Marka,
                    KategoriId = request.KategoriId,
                    Beden = request.Beden,
                    Renk = request.Renk,
                    AlisFiyati = request.AlisFiyati,
                    SatisFiyati = request.SatisFiyati,
                    StokAdedi = 0,
                    KritikStokEsigi = request.KritikStokEsigi
                };

            if (product.Id == 0)
            {
                _dbContext.Products.Add(product);
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        product.StokAdedi = checked(product.StokAdedi + request.Miktar);
        var movement = new StockMovement
        {
            ProductId = product.Id,
            Product = product,
            HareketTipi = HareketTipi.Giris,
            Miktar = request.Miktar,
            BirimFiyat = product.AlisFiyati,
            Aciklama = "Stok girişi"
        };

        _dbContext.StockMovements.Add(movement);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveStockAsync(
        int productId,
        int miktar,
        string? aciklama,
        CancellationToken cancellationToken = default)
    {
        if (productId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(productId));
        }

        if (miktar <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(miktar), "Çıkarılacak miktar sıfırdan büyük olmalıdır.");
        }

        var product = await _dbContext.Products.SingleOrDefaultAsync(item => item.Id == productId, cancellationToken)
            ?? throw new InventoryOperationException("Seçili ürün bulunamadı.");

        if (product.StokAdedi < miktar)
        {
            throw new InventoryOperationException("Yetersiz stok. Mevcut stoktan fazla ürün çıkarılamaz.");
        }

        product.StokAdedi -= miktar;
        _dbContext.StockMovements.Add(new StockMovement
        {
            ProductId = product.Id,
            Product = product,
            HareketTipi = HareketTipi.Cikis,
            Miktar = miktar,
            BirimFiyat = product.SatisFiyati,
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? "Satış / stok çıkışı" : aciklama.Trim()
        });

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private static void ValidateNewProductRequest(AddStockRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Ad) ||
            string.IsNullOrWhiteSpace(request.Marka) ||
            string.IsNullOrWhiteSpace(request.Beden) ||
            string.IsNullOrWhiteSpace(request.Renk))
        {
            throw new ArgumentException("Yeni ürün için ad, marka, beden ve renk zorunludur.");
        }

        if (request.KategoriId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request.KategoriId));
        }

        if (request.AlisFiyati < 0 || request.SatisFiyati < 0)
        {
            throw new ArgumentException("Fiyatlar negatif olamaz.");
        }

        if (request.KritikStokEsigi < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request.KritikStokEsigi));
        }
    }
}

internal sealed class InventoryOperationException(string message) : InvalidOperationException(message);
