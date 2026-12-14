using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigurePurchasing(ModelBuilder model)
    {
        model.Entity<Supplier>(entry =>
        {
            entry.ToTable("Suppliers", table => table.HasCheckConstraint("CK_Suppliers_Identity", """
                "Code" ~ '^[A-Z0-9][A-Z0-9_-]{1,29}$' AND length(btrim("Company")) > 0
                  AND ("TaxNumber" IS NULL OR "TaxNumber" ~ '^[0-9]{10,11}$')
                """));
            entry.Property(x => x.Code).HasMaxLength(30);
            entry.Property(x => x.Company).HasMaxLength(160);
            entry.Property(x => x.CompanyKey).HasMaxLength(160);
            entry.Property(x => x.Contact).HasMaxLength(120);
            entry.Property(x => x.Phone).HasMaxLength(32);
            entry.Property(x => x.Email).HasMaxLength(160);
            entry.Property(x => x.Address).HasMaxLength(500);
            entry.Property(x => x.TaxNumber).HasMaxLength(11);
            entry.Property(x => x.TaxOffice).HasMaxLength(120);
            entry.Property(x => x.Note).HasMaxLength(500);
            entry.Property(x => x.Version).IsRowVersion();
            entry.HasIndex(x => x.Code).IsUnique();
            entry.HasIndex(x => x.TaxNumber).IsUnique();
            entry.HasIndex(x => new { x.IsActive, x.CompanyKey, x.Id });
        });
        model.Entity<PurchaseOrder>(entry =>
        {
            entry.ToTable("PurchaseOrders", table => table.HasCheckConstraint("CK_PurchaseOrders_StateDates", """
                "Status" BETWEEN 1 AND 8 AND ("ExpectedDate" IS NULL OR "ExpectedDate" >= "OrderDate")
                AND ("Status" NOT IN (3, 5, 6, 7) OR "ApprovedBy" IS NOT NULL)
                """));
            entry.Property(x => x.Number).HasMaxLength(40);
            entry.Property(x => x.Note).HasMaxLength(500);
            entry.Property(x => x.Version).IsRowVersion();
            entry.HasIndex(x => x.Number).IsUnique();
            entry.HasIndex(x => new { x.WarehouseId, x.Status, x.OrderDate, x.Id });
            entry.HasIndex(x => new { x.SupplierId, x.OrderDate, x.Id });
            entry.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<User>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<User>().WithMany().HasForeignKey(x => x.ApprovedBy).OnDelete(DeleteBehavior.Restrict);
            entry.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<PurchaseOrderLine>(entry =>
        {
            entry.ToTable("PurchaseOrderLines", table => table.HasCheckConstraint("CK_PurchaseOrderLines_Quantities", """
                "Requested" BETWEEN 1 AND 100000 AND "Approved" BETWEEN 0 AND "Requested"
                AND "Received" >= 0 AND "Cancelled" >= 0 AND "Received"::bigint + "Cancelled" <= "Approved"
                AND "UnitCostKurus" BETWEEN 0 AND 1000000000
                """));
            entry.HasAlternateKey(x => new { x.OrderId, x.Id });
            entry.HasIndex(x => new { x.OrderId, x.ProductId }).IsUnique();
            entry.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PurchaseReceipt>(entry =>
        {
            entry.ToTable("PurchaseReceipts");
            entry.Property(x => x.Document).HasMaxLength(100);
            entry.Property(x => x.Note).HasMaxLength(500);
            entry.HasIndex(x => new { x.SupplierId, x.Document }).IsUnique();
            entry.HasAlternateKey(x => new { x.OrderId, x.Id });
            entry.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<User>().WithMany().HasForeignKey(x => x.ReceivedBy).OnDelete(DeleteBehavior.Restrict);
            entry.HasMany(x => x.Lines).WithOne().HasForeignKey(x => new { x.OrderId, x.ReceiptId })
                .HasPrincipalKey(x => new { x.OrderId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PurchaseReceiptLine>(entry =>
        {
            entry.ToTable("PurchaseReceiptLines", table => table.HasCheckConstraint("CK_PurchaseReceiptLines_QuantityCost", """
                "Quantity" BETWEEN 1 AND 100000 AND "UnitCostKurus" BETWEEN 0 AND 1000000000
                """));
            entry.HasIndex(x => new { x.ReceiptId, x.OrderLineId }).IsUnique();
            entry.HasOne<PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.OrderId, x.OrderLineId })
                .HasPrincipalKey(x => new { x.OrderId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne(x => x.Movement).WithOne().HasForeignKey<PurchaseReceiptLine>(x => x.MovementId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<PurchaseEvent>(entry =>
        {
            entry.ToTable("PurchaseEvents", table => table.HasCheckConstraint("CK_PurchaseEvents_Action", """
                "Action" BETWEEN 1 AND 10 AND "Status" BETWEEN 1 AND 8
                AND (("Action" = 4) = ("RecommendedApproval" IS NOT NULL))
                AND (("Action" = 8) = ("ReceiptId" IS NOT NULL))
                """));
            entry.Property(x => x.Fingerprint).HasMaxLength(64);
            entry.Property(x => x.Note).HasMaxLength(500);
            entry.Property(x => x.Document).HasMaxLength(100);
            entry.HasIndex(x => new { x.OrderId, x.Action, x.Document }).IsUnique();
            entry.HasIndex(x => new { x.ActorId, x.Key }).IsUnique();
            entry.HasIndex(x => new { x.OrderId, x.Id });
            entry.HasOne<PurchaseOrder>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<PurchaseReceipt>().WithMany().HasForeignKey(x => new { x.OrderId, x.ReceiptId })
                .HasPrincipalKey(x => new { x.OrderId, x.Id }).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
