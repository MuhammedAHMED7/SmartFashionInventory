using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SmartFashionInventory.Entities;

namespace SmartFashionInventory.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Seller> Sellers => Set<Seller>();

    public static AppDbContext CreateFromDevelopmentSettings(string? basePath = null)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath ?? AppContext.BaseDirectory)
            .AddJsonFile("appsettings.Development.json", optional: false, reloadOnChange: false)
            .Build();

        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "ConnectionStrings:DefaultConnection appsettings.Development.json içinde bulunamadı.");
        }

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new AppDbContext(options);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Ad).HasColumnName("Name").HasMaxLength(150).IsRequired();
            entity.Property(category => category.Aciklama).HasColumnName("Description").HasMaxLength(500);
            entity.HasIndex(category => category.Ad).IsUnique();
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.Id);
            entity.Property(product => product.Ad).HasColumnName("Name").HasMaxLength(200).IsRequired();
            entity.Property(product => product.Marka).HasColumnName("StockCode").HasMaxLength(50).IsRequired();
            entity.Property(product => product.KategoriId).HasColumnName("CategoryId");
            entity.Property(product => product.Beden).HasColumnName("Size").HasMaxLength(30).IsRequired();
            entity.Property(product => product.Renk).HasColumnName("Color").HasMaxLength(50).IsRequired();
            entity.Property(product => product.AlisFiyati).HasColumnName("PurchasePrice").HasPrecision(18, 2);
            entity.Property(product => product.SatisFiyati).HasColumnName("SalePrice").HasPrecision(18, 2);
            entity.Property(product => product.StokAdedi).HasColumnName("CurrentStock");
            entity.Property(product => product.KritikStokEsigi).HasColumnName("CriticalStockThreshold");
            entity.HasIndex(product => new { product.Ad, product.Marka, product.Beden, product.Renk }).IsUnique();
            entity.HasOne(product => product.Category)
                .WithMany(category => category.Products)
                .HasForeignKey(product => product.KategoriId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StockMovement>(entity =>
        {
            entity.ToTable("StockMovements");
            entity.HasKey(movement => movement.Id);
            entity.Property(movement => movement.HareketTipi).HasColumnName("MovementType");
            entity.Property(movement => movement.Miktar).HasColumnName("Quantity");
            entity.Property(movement => movement.BirimFiyat).HasColumnName("UnitPrice").HasPrecision(18, 2);
            entity.Property(movement => movement.Aciklama).HasColumnName("Notes").HasMaxLength(500);
            entity.Property(movement => movement.IslemTarihi).HasColumnName("MovementDate");
            entity.HasOne(movement => movement.Product)
                .WithMany(product => product.StockMovements)
                .HasForeignKey(movement => movement.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Seller>(entity =>
        {
            entity.ToTable("Sellers");
            entity.HasKey(seller => seller.Id);
            entity.Property(seller => seller.KullaniciAdi).HasMaxLength(50).IsRequired();
            entity.Property(seller => seller.Sifre).HasMaxLength(200).IsRequired();
            entity.Property(seller => seller.AdSoyad).HasMaxLength(150).IsRequired();
            entity.HasIndex(seller => seller.KullaniciAdi).IsUnique();
        });
    }

    public override int SaveChanges()
    {
        ApplyAuditTimestamps();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditTimestamps();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ApplyAuditTimestamps()
    {
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<Category>())
        {
            entry.Entity.Validate();
        }

        foreach (var entry in ChangeTracker.Entries<Product>())
        {
            entry.Entity.Validate();
        }

        foreach (var entry in ChangeTracker.Entries<StockMovement>())
        {
            entry.Entity.Validate();
        }

        foreach (var entry in ChangeTracker.Entries<Seller>())
        {
            entry.Entity.Validate();
        }

        foreach (var entry in ChangeTracker.Entries<IAuditable>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Property(entity => entity.CreatedAt).IsModified = false;
                entry.Entity.UpdatedAt = now;
            }
        }
    }
}
