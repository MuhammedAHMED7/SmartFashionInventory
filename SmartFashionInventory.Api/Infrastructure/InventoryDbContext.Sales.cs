using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigureSales(ModelBuilder model)
    {
        model.Entity<SaleOrder>(x =>
        {
            x.ToTable("SaleOrders", t => t.HasCheckConstraint("CK_SaleOrders_State", """ "Status" BETWEEN 1 AND 6 """));
            x.Property(o => o.Number).HasMaxLength(40);
            x.Property(o => o.Version).IsRowVersion();
            x.HasIndex(o => o.Number).IsUnique();
            x.HasIndex(o => new { o.LocationId, o.Status, o.UpdatedAt, o.Id });
            x.HasIndex(o => new { o.SellerId, o.UpdatedAt, o.Id });
            x.HasOne(o => o.Location).WithMany().HasForeignKey(o => o.LocationId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<User>().WithMany().HasForeignKey(o => o.SellerId).OnDelete(DeleteBehavior.Restrict);
            x.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<SaleOrderLine>(x =>
        {
            x.ToTable("SaleOrderLines", t => t.HasCheckConstraint("CK_SaleOrderLines_Quote", """
                "Quantity" BETWEEN 1 AND 10000 AND "QuotedKurus" BETWEEN 0 AND 100000000000
                AND "QuotedOnHand" >= "QuotedReserved" AND "QuotedReserved" >= 0
                """));
            x.HasIndex(l => new { l.OrderId, l.ProductId }).IsUnique();
            x.HasOne(l => l.Product).WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<RegisterSale>(x =>
        {
            x.ToTable("RegisterSales", t => t.HasCheckConstraint("CK_RegisterSales_Total", """ "GrossKurus" >= 0 """));
            x.HasOne(s => s.Order).WithOne().HasForeignKey<RegisterSale>(s => s.OrderId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<User>().WithMany().HasForeignKey(s => s.CashierId).OnDelete(DeleteBehavior.Restrict);
            x.HasMany(s => s.Lines).WithOne().HasForeignKey(l => l.SaleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<RegisterSaleLine>(x =>
        {
            x.ToTable("RegisterSaleLines", t => t.HasCheckConstraint("CK_RegisterSaleLines_Amounts", """
                "Quantity" BETWEEN 1 AND 10000 AND "UnitKurus" BETWEEN 0 AND 100000000000
                """));
            x.HasAlternateKey(l => new { l.SaleId, l.Id });
            x.HasIndex(l => new { l.SaleId, l.ProductId }).IsUnique();
            x.Property(l => l.Sku).HasMaxLength(64);
            x.Property(l => l.Name).HasMaxLength(160);
            x.Property(l => l.Size).HasMaxLength(80);
            x.Property(l => l.Color).HasMaxLength(80);
            x.HasOne<Product>().WithMany().HasForeignKey(l => l.ProductId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne(l => l.Movement).WithOne().HasForeignKey<RegisterSaleLine>(l => l.MovementId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SaleSlip>(x =>
        {
            x.ToTable("SaleSlips");
            x.HasKey(s => s.SaleId);
            x.HasIndex(s => s.Number).IsUnique();
            x.Property(s => s.Number).HasMaxLength(32);
            x.Property(s => s.StoreName).HasMaxLength(160);
            x.Property(s => s.Seller).HasMaxLength(160);
            x.Property(s => s.Cashier).HasMaxLength(160);
            x.Property(s => s.Location).HasMaxLength(160);
            x.HasOne<RegisterSale>().WithOne().HasForeignKey<SaleSlip>(s => s.SaleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SaleRefund>(x =>
        {
            x.ToTable("SaleRefunds", t => t.HasCheckConstraint("CK_SaleRefunds_Decision", """
                ("Status" = 1 AND "DecidedBy" IS NULL AND "Number" IS NULL)
                OR ("Status" = 2 AND "DecidedBy" IS NOT NULL AND "Number" IS NOT NULL)
                OR ("Status" = 3 AND "DecidedBy" IS NOT NULL AND "Number" IS NULL)
                """));
            x.HasAlternateKey(r => new { r.SaleId, r.Id });
            x.HasIndex(r => r.Number).IsUnique();
            x.HasIndex(r => new { r.Status, r.CreatedAt, r.Id });
            x.Property(r => r.Number).HasMaxLength(32);
            x.Property(r => r.Reason).HasMaxLength(500);
            x.Property(r => r.Version).IsRowVersion();
            x.HasOne<RegisterSale>().WithMany().HasForeignKey(r => r.SaleId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<User>().WithMany().HasForeignKey(r => r.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<User>().WithMany().HasForeignKey(r => r.DecidedBy).OnDelete(DeleteBehavior.Restrict);
            x.HasMany(r => r.Lines).WithOne().HasForeignKey(l => new { l.SaleId, l.RefundId })
                .HasPrincipalKey(r => new { r.SaleId, r.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SaleRefundLine>(x =>
        {
            x.ToTable("SaleRefundLines", t => t.HasCheckConstraint("CK_SaleRefundLines_Condition", """
                "Quantity" BETWEEN 1 AND 10000 AND "Condition" IN (1, 2)
                """));
            x.HasIndex(l => new { l.RefundId, l.SaleLineId, l.Condition }).IsUnique();
            x.HasOne(l => l.SaleLine).WithMany().HasForeignKey(l => new { l.SaleId, l.SaleLineId })
                .HasPrincipalKey(l => new { l.SaleId, l.Id }).OnDelete(DeleteBehavior.Restrict);
            x.HasOne(l => l.Movement).WithOne().HasForeignKey<SaleRefundLine>(l => l.MovementId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SalesEvent>(x =>
        {
            x.ToTable("SalesEvents", t => t.HasCheckConstraint("CK_SalesEvents_Action", """
                "Action" BETWEEN 1 AND 10 AND (("Action" >= 7) = ("RefundId" IS NOT NULL))
                AND (("Action" = 8) = ("Recommendation" IS NOT NULL))
                """));
            x.Property(e => e.Fingerprint).HasMaxLength(64);
            x.Property(e => e.Note).HasMaxLength(500);
            x.HasIndex(e => new { e.ActorId, e.Key }).IsUnique();
            x.HasIndex(e => new { e.OrderId, e.RefundId, e.Id });
            x.HasOne<SaleOrder>().WithMany().HasForeignKey(e => e.OrderId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<SaleRefund>().WithMany().HasForeignKey(e => e.RefundId).OnDelete(DeleteBehavior.Restrict);
            x.HasOne<User>().WithMany().HasForeignKey(e => e.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
