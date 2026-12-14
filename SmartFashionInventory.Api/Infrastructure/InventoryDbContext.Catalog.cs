using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Contracts;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigureCatalog(ModelBuilder model)
    {
        model.Entity<Category>(category =>
        {
            category.Property(c => c.NameKey).HasMaxLength(160);
            category.HasIndex(c => c.NameKey).IsUnique();
        });
        model.Entity<CatalogValue>(value =>
        {
            value.ToTable("CatalogValues", table => table.HasCheckConstraint("CK_CatalogValues_Kind", """
                "Kind" BETWEEN 1 AND 3
                """));
            value.Property(v => v.Name).HasMaxLength(80);
            value.Property(v => v.NameKey).HasMaxLength(160);
            value.HasIndex(v => new { v.Kind, v.NameKey }).IsUnique();
        });
        model.Entity<Product>(product =>
        {
            product.Property(p => p.StyleCode).HasMaxLength(48);
            product.Property(p => p.NameKey).HasMaxLength(320);
            product.Property(p => p.Barcode).HasMaxLength(32);
            product.Property(p => p.ProductType).HasMaxLength(80);
            product.Property(p => p.Description).HasMaxLength(1000);
            product.Property(p => p.Version).IsRowVersion();
            product.HasIndex(p => p.Barcode).IsUnique();
            product.HasIndex(p => p.NameKey);
            product.HasIndex(p => new { p.StyleCode, p.SizeOptionId, p.ColorOptionId }).IsUnique();
            product.HasOne(p => p.BrandOption).WithMany().HasForeignKey(p => p.BrandOptionId).OnDelete(DeleteBehavior.Restrict);
            product.HasOne(p => p.SizeOption).WithMany().HasForeignKey(p => p.SizeOptionId).OnDelete(DeleteBehavior.Restrict);
            product.HasOne(p => p.ColorOption).WithMany().HasForeignKey(p => p.ColorOptionId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<ProductImage>(image =>
        {
            image.ToTable("ProductImages", table => table.HasCheckConstraint("CK_ProductImages_Length", """
                octet_length("Png") BETWEEN 45 AND 1048576
                """));
            image.HasKey(i => i.ProductId);
            image.HasOne<Product>().WithOne().HasForeignKey<ProductImage>(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<InventoryStock>().HasIndex(s => new { s.LocationId, s.ProductId });
        model.Entity<StockMovement>(movement =>
        {
            movement.Property(m => m.Reason).HasMaxLength(500);
            movement.Property(m => m.Document).HasMaxLength(100);
            movement.HasOne<StockMovement>().WithMany().HasForeignKey(m => m.OriginalMovementId).OnDelete(DeleteBehavior.Restrict);
            movement.HasIndex(m => m.OriginalMovementId).IsUnique();
            movement.HasIndex(m => new { m.LocationId, m.OccurredAt, m.Id });
            movement.ToTable("StockMovements", table => table.HasCheckConstraint("CK_StockMovements_Adjustment", """
                "Kind" = 1 OR
                ("Kind" BETWEEN 2 AND 10 AND "ActorUserId" IS NOT NULL AND "Reason" IS NOT NULL AND length(btrim("Reason")) > 0
                 AND (("Kind" = 3) = ("OriginalMovementId" IS NOT NULL))
                 AND ((("Kind" = 10) AND "Delta" = 0) OR ("Kind" <> 10 AND "Delta" <> 0))
                 AND ("Kind" NOT IN (4, 8) OR "Delta" < 0) AND ("Kind" NOT IN (5, 6, 7, 9) OR "Delta" > 0))
                """));
        });
        model.Entity<InventoryAdjustment>(adjustment =>
        {
            adjustment.ToTable("InventoryAdjustments", table => table.HasCheckConstraint("CK_InventoryAdjustments_Decision", """
                "Delta" <> 0 AND "ExpectedVersion" BETWEEN 0 AND 4294967295 AND
                (("Status" = 0 AND "DecidedBy" IS NULL AND "DecidedAt" IS NULL AND "DecisionKey" IS NULL AND "DecisionReason" IS NULL AND "MovementId" IS NULL AND "ResultOnHand" IS NULL)
                OR ("Status" IN (1, 2) AND "DecidedBy" IS NOT NULL AND "DecidedAt" IS NOT NULL AND "DecisionKey" IS NOT NULL AND "DecisionReason" IS NOT NULL
                AND (("Status" = 1 AND "MovementId" IS NOT NULL AND "ResultOnHand" >= 0 AND "ResultOnHand" IS NOT NULL)
                   OR ("Status" = 2 AND "MovementId" IS NULL AND "ResultOnHand" IS NULL))))
                """));
            adjustment.Property(a => a.Reason).HasMaxLength(500);
            adjustment.Property(a => a.Document).HasMaxLength(100);
            adjustment.Property(a => a.DecisionReason).HasMaxLength(500);
            adjustment.HasOne<Product>().WithMany().HasForeignKey(a => a.ProductId).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasOne<InventoryLocation>().WithMany().HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasOne<User>().WithMany().HasForeignKey(a => a.RequestedBy).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasOne<User>().WithMany().HasForeignKey(a => a.DecidedBy).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasOne<StockMovement>().WithMany().HasForeignKey(a => a.OriginalMovementId).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasOne<StockMovement>().WithMany().HasForeignKey(a => a.MovementId).OnDelete(DeleteBehavior.Restrict);
            adjustment.HasIndex(a => new { a.RequestedBy, a.RequestKey }).IsUnique();
            adjustment.HasIndex(a => new { a.DecidedBy, a.DecisionKey }).IsUnique();
            adjustment.HasIndex(a => a.MovementId).IsUnique();
            adjustment.HasIndex(a => new { a.LocationId, a.Status, a.Id });
        });
    }
}
