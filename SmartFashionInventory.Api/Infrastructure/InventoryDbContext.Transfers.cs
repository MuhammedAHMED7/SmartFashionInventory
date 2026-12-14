using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigureTransfers(ModelBuilder model)
    {
        model.Entity<StockRequest>(request =>
        {
            request.ToTable("StockRequests", t => t.HasCheckConstraint("CK_StockRequests_RouteState", """
                "FromLocationId" <> "ToLocationId" AND "Status" BETWEEN 1 AND 11
                """));
            request.HasIndex(x => x.Number).IsUnique();
            request.HasIndex(x => new { x.FromLocationId, x.Status, x.Id });
            request.HasIndex(x => new { x.ToLocationId, x.Status, x.Id });
            request.Property(x => x.Number).HasMaxLength(40);
            request.Property(x => x.Note).HasMaxLength(500);
            request.Property(x => x.Version).IsRowVersion();
            request.HasOne<User>().WithMany().HasForeignKey(x => x.RequestedBy).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<InventoryLocation>().WithMany().HasForeignKey(x => x.FromLocationId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<InventoryLocation>().WithMany().HasForeignKey(x => x.ToLocationId).OnDelete(DeleteBehavior.Restrict);
            request.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StockRequestLine>(line =>
        {
            line.ToTable("StockRequestLines", t => t.HasCheckConstraint("CK_StockRequestLines_Quantities", """
                "Requested" BETWEEN 1 AND 100000 AND "Approved" BETWEEN 0 AND "Requested"
                AND "Shipped" >= 0 AND "Cancelled" >= 0 AND "Shipped"::bigint + "Cancelled" <= "Approved"
                AND "Received" >= 0 AND "Returned" >= 0 AND "WrittenOff" >= 0
                AND "Received"::bigint + "Returned" + "WrittenOff" <= "Shipped"
                """));
            line.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
            line.HasIndex(x => new { x.RequestId, x.ProductId }).IsUnique();
        });
        model.Entity<StockTransfer>(batch =>
        {
            batch.ToTable("StockTransfers", t => t.HasCheckConstraint("CK_StockTransfers_Shipment", """
                ("Kind" = 5 AND "ShipmentId" IS NULL) OR ("Kind" IN (6, 8, 9, 10) AND "ShipmentId" IS NOT NULL)
                """));
            batch.Property(x => x.Reference).HasMaxLength(100);
            batch.Property(x => x.Note).HasMaxLength(500);
            batch.HasIndex(x => new { x.RequestId, x.Kind, x.Reference }).IsUnique();
            batch.HasOne<StockRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
            batch.HasOne<StockTransfer>().WithMany().HasForeignKey(x => x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
            batch.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
            batch.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.StockTransferId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StockTransferLine>(line =>
        {
            line.ToTable("StockTransferLines", t => t.HasCheckConstraint("CK_StockTransferLines_Quantities", """
                "Quantity" BETWEEN 1 AND 100000 AND "Received" >= 0 AND "Settled" >= 0 AND "Reported" >= 0
                AND "Received"::bigint + "Settled" + "Reported" <= "Quantity"
                AND ("ShipmentLineId" IS NULL OR ("Received" = 0 AND "Settled" = 0 AND "Reported" = 0))
                """));
            line.HasIndex(x => new { x.StockTransferId, x.RequestLineId }).IsUnique();
            line.HasOne<StockRequestLine>().WithMany().HasForeignKey(x => x.RequestLineId).OnDelete(DeleteBehavior.Restrict);
            line.HasOne<StockTransferLine>().WithMany().HasForeignKey(x => x.ShipmentLineId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StockRequestEvent>(operation =>
        {
            operation.ToTable("StockRequestEvents", t => t.HasCheckConstraint("CK_StockRequestEvents_Action", """
                "Action" BETWEEN 1 AND 11 AND "Status" BETWEEN 1 AND 11
                """));
            operation.Property(x => x.Fingerprint).HasMaxLength(64);
            operation.Property(x => x.Note).HasMaxLength(500);
            operation.HasIndex(x => new { x.ActorId, x.Key }).IsUnique();
            operation.HasIndex(x => new { x.RequestId, x.Id });
            operation.HasOne<StockRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
            operation.HasOne<User>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
