using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigureStore(ModelBuilder model)
    {
        model.Entity<StoreSetupGrant>(grant =>
        {
            grant.ToTable("StoreSetupGrant", table =>
            {
                table.HasCheckConstraint("CK_StoreSetupGrant_Singleton", """ "Id" = 1 """);
                table.HasCheckConstraint("CK_StoreSetupGrant_State", """
                    ("CodeHash" IS NULL AND "ExpiresAt" IS NULL AND "ConsumedAt" IS NOT NULL)
                    OR (length("CodeHash") = 64 AND "CodeHash" IS NOT NULL AND "ExpiresAt" IS NOT NULL AND "ConsumedAt" IS NULL)
                    """);
            });
            grant.Property(x => x.Id).ValueGeneratedNever();
            grant.Property(x => x.CodeHash).HasMaxLength(64);
        });
        model.Entity<StoreSettings>(store =>
        {
            store.ToTable("StoreSettings", table =>
            {
                table.HasCheckConstraint("CK_StoreSettings_Singleton", """ "Id" = 1 """);
                table.HasCheckConstraint("CK_StoreSettings_Name", """ btrim("Name") <> '' AND "Version" > 0 """);
                table.HasCheckConstraint("CK_StoreSettings_Logo", """ "Logo" IS NULL OR octet_length("Logo") BETWEEN 45 AND 1048576 """);
            });
            store.Property(x => x.Id).ValueGeneratedNever();
            store.Property(x => x.Name).HasMaxLength(48);
            store.Property(x => x.Phone).HasMaxLength(32);
            store.Property(x => x.Email).HasMaxLength(254);
            store.Property(x => x.Address).HasMaxLength(400);
            store.Property(x => x.Version).IsConcurrencyToken();
        });
    }
}
