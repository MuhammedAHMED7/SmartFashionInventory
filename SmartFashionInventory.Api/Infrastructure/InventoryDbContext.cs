using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public const string Schema = "sfi_v3";
    public DbSet<Product> Products => Set<Product>();
    public DbSet<InventoryStock> Stocks => Set<InventoryStock>();
    public DbSet<StockMovement> Movements => Set<StockMovement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);
        ConfigureIdentity(model);
        ConfigureStaffSessions(model);
        ConfigureInventory(model);
        ConfigureCatalog(model);
        ConfigureTransfers(model);
        ConfigurePurchasing(model);
        ConfigureSales(model);
        ConfigureNotices(model);
        ConfigureStore(model);
    }

    private static void ConfigureIdentity(ModelBuilder model)
    {
        model.Entity<RoleDefinition>(role =>
        {
            role.ToTable("Roles");
            role.HasKey(r => r.Id);
            role.Property(r => r.Id).ValueGeneratedNever();
            role.Property(r => r.Code).HasMaxLength(40);
            role.Property(r => r.Name).HasMaxLength(80);
            role.HasIndex(r => r.Code).IsUnique();
            role.HasData(StoreRoles.All);
        });
        model.Entity<User>(user =>
        {
            user.ToTable("Users", table =>
            {
                table.HasCheckConstraint("CK_Users_Status", """ "Status" BETWEEN 0 AND 3 """);
                table.HasCheckConstraint("CK_Users_ActiveRole", """ "Status" <> 1 OR "RoleId" IS NOT NULL """);
                table.HasCheckConstraint("CK_Users_ActiveManager", $""" "RoleId" IS DISTINCT FROM {StoreRoles.PrimaryManager} OR "Status" = 1 """);
                table.HasCheckConstraint("CK_Users_Identity", """ btrim("NormalizedUsername") <> '' AND btrim("DisplayName") <> '' AND btrim("PasswordHash") <> '' """);
            });
            user.Property(u => u.Username).HasMaxLength(80);
            user.Property(u => u.NormalizedUsername).HasMaxLength(80);
            user.Property(u => u.DisplayName).HasMaxLength(160);
            user.Property(u => u.WorkEmail).HasMaxLength(254);
            user.Property(u => u.PasswordHash).HasMaxLength(512);
            user.HasIndex(u => u.NormalizedUsername).IsUnique();
            user.HasIndex(u => u.RoleId).IsUnique().HasDatabaseName("UX_Users_OnePrimaryManager")
                .HasFilter($""" "RoleId" = {StoreRoles.PrimaryManager} """);
            user.HasOne<RoleDefinition>().WithMany().HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Permission>(permission =>
        {
            permission.ToTable("Permissions", table => table.HasCheckConstraint("CK_Permissions_Delegation",
                """ NOT ("OwnerOnly" AND "Delegable") """));
            permission.Property(p => p.Code).HasMaxLength(80);
            permission.HasIndex(p => p.Code).IsUnique();
        });
        model.Entity<RolePermission>(grant =>
        {
            grant.ToTable("RolePermissions");
            grant.HasKey(g => new { g.RoleId, g.PermissionId });
            grant.HasOne<RoleDefinition>().WithMany().HasForeignKey(g => g.RoleId).OnDelete(DeleteBehavior.Restrict);
            grant.HasOne<Permission>().WithMany().HasForeignKey(g => g.PermissionId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<UserPermission>(grant =>
        {
            grant.ToTable("UserPermissions", table =>
            {
                table.HasCheckConstraint("CK_UserPermissions_Grantor", """ "UserId" <> "GrantedByUserId" """);
                table.HasCheckConstraint("CK_UserPermissions_Times", """
                    ("ExpiresAt" IS NULL OR "ExpiresAt" > "GrantedAt") AND
                    ("RevokedAt" IS NULL OR "RevokedAt" >= "GrantedAt")
                    """);
            });
            grant.HasOne<User>().WithMany().HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Restrict);
            grant.HasOne<User>().WithMany().HasForeignKey(g => g.GrantedByUserId).OnDelete(DeleteBehavior.Restrict);
            grant.HasOne<Permission>().WithMany().HasForeignKey(g => g.PermissionId).OnDelete(DeleteBehavior.Restrict);
            grant.HasOne<InventoryLocation>().WithMany().HasForeignKey(g => g.LocationId).OnDelete(DeleteBehavior.Restrict);
            grant.HasIndex(g => new { g.UserId, g.PermissionId }).HasDatabaseName("UX_UserPermissions_OpenGlobal")
                .IsUnique().HasFilter(""" "RevokedAt" IS NULL AND "LocationId" IS NULL """);
            grant.HasIndex(g => new { g.UserId, g.PermissionId, g.LocationId }).HasDatabaseName("UX_UserPermissions_OpenLocation")
                .IsUnique().HasFilter(""" "RevokedAt" IS NULL AND "LocationId" IS NOT NULL """);
        });
        model.Entity<UserLocationAssignment>(assignment =>
        {
            assignment.ToTable("UserLocationAssignments");
            assignment.HasKey(a => new { a.UserId, a.LocationId });
            assignment.HasOne<User>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Restrict);
            assignment.HasOne<InventoryLocation>().WithMany().HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<EmployeeRequest>(request =>
        {
            request.ToTable("EmployeeRequests", table =>
            {
                table.HasCheckConstraint("CK_EmployeeRequests_NoManager", $""" "RequestedRoleId" <> {StoreRoles.PrimaryManager} """);
                table.HasCheckConstraint("CK_EmployeeRequests_Decision", """
                    ("Status" = 0 AND "DecidedByUserId" IS NULL AND "DecidedAt" IS NULL) OR
                    ("Status" IN (1, 2) AND "DecidedByUserId" IS NOT NULL AND "DecidedAt" IS NOT NULL AND "DecidedAt" >= "RequestedAt")
                    """);
            });
            request.Property(r => r.DecisionReason).HasMaxLength(500);
            request.HasIndex(r => r.ApplicantUserId).IsUnique().HasFilter(""" "Status" = 0 """);
            request.HasOne<InventoryLocation>().WithMany().HasForeignKey(r => r.RequestedLocationId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<User>().WithMany().HasForeignKey(r => r.ApplicantUserId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<User>().WithMany().HasForeignKey(r => r.DecidedByUserId).OnDelete(DeleteBehavior.Restrict);
            request.HasOne<RoleDefinition>().WithMany().HasForeignKey(r => r.RequestedRoleId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<StoreAuthority>(authority =>
        {
            authority.ToTable("StoreAuthority", table => table.HasCheckConstraint("CK_StoreAuthority_Singleton",
                $""" "Id" = {StoreAuthority.SingletonId} """));
            authority.Property(a => a.Id).ValueGeneratedNever();
            authority.Property(a => a.RecoveryHash).HasMaxLength(64);
            authority.HasOne<User>().WithMany().HasForeignKey(a => a.ManagerUserId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private static void ConfigureStaffSessions(ModelBuilder model)
    {
        model.Entity<UserSession>(session =>
        {
            session.ToTable("StaffSessions");
            session.Property(s => s.AccessHash).HasMaxLength(64);
            session.HasIndex(s => s.AccessHash).IsUnique();
            session.HasOne<User>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<SessionRefresh>(token =>
        {
            token.ToTable("StaffSessionRefreshes");
            token.HasKey(t => t.Hash);
            token.Property(t => t.Hash).HasMaxLength(64);
            token.HasOne<UserSession>().WithMany().HasForeignKey(t => t.SessionId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<AccountReview>(review =>
        {
            review.ToTable("EmployeeRequestReviews");
            review.HasKey(r => new { r.RequestId, r.ReviewerId });
            review.Property(r => r.Reason).HasMaxLength(500);
            review.HasOne<EmployeeRequest>().WithMany().HasForeignKey(r => r.RequestId).OnDelete(DeleteBehavior.Restrict);
            review.HasOne<User>().WithMany().HasForeignKey(r => r.ReviewerId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AuthorityTransfer>(transfer =>
        {
            transfer.ToTable("AuthorityTransfers");
            transfer.Property(t => t.CodeHash).HasMaxLength(64);
            transfer.HasIndex(t => t.CodeHash).IsUnique();
            transfer.HasOne<User>().WithMany().HasForeignKey(t => t.FromUserId).OnDelete(DeleteBehavior.Restrict);
            transfer.HasOne<User>().WithMany().HasForeignKey(t => t.ToUserId).OnDelete(DeleteBehavior.Restrict);
        });

        var permissions = new (int Id, string Code, bool OwnerOnly, bool Delegable)[]
        {
            (1, "requests.review", false, false), (2, "requests.recommend", false, false),
            (3, "employees.read", false, true), (4, "history.read", false, true),
            (5, "employees.manage", true, false), (6, "permissions.manage", true, false),
            (7, "catalog.read", false, true), (8, "inventory.read", false, true), (9, "inventory.propose", false, false),
            (10, "catalog.manage", true, false), (11, "inventory.approve", true, false),
            (12, "transfers.request", false, false), (13, "transfers.warehouse", false, false),
            (14, "transfers.review", false, true), (15, "transfers.resolve", true, false),
            (16, "purchases.manage", false, false), (17, "purchases.review", false, true),
            (18, "purchases.receive", false, false), (19, "purchases.decide", true, false),
            (20, "sales.request", false, false), (21, "sales.checkout", false, false),
            (22, "sales.review", false, true), (23, "sales.return.decide", true, false)
        };
        model.Entity<Permission>().HasData(permissions.Select(p => new { p.Id, p.Code, p.OwnerOnly, p.Delegable }));
        model.Entity<RolePermission>().HasData(
            new[] { 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 19, 23 }.Select(id => new RolePermission { RoleId = 1, PermissionId = id })
                .Concat(new[] { 1, 2 }.Select(id => new RolePermission { RoleId = 2, PermissionId = id }))
                .Concat(Enumerable.Range(3, 5).SelectMany(role => new[] { 7, 8 }.Select(id => new RolePermission { RoleId = role, PermissionId = id })))
                .Concat(new[] { 3, 6 }.Select(role => new RolePermission { RoleId = role, PermissionId = 9 }))
                .Concat([new RolePermission { RoleId = 3, PermissionId = 12 }, new RolePermission { RoleId = 6, PermissionId = 13 },
                    new RolePermission { RoleId = 6, PermissionId = 18 }, new RolePermission { RoleId = 7, PermissionId = 16 },
                    new RolePermission { RoleId = 4, PermissionId = 20 }, new RolePermission { RoleId = 5, PermissionId = 21 }]));
    }

    private static void ConfigureInventory(ModelBuilder model)
    {
        model.Entity<Category>(category =>
        {
            category.ToTable("Categories");
            category.Property(c => c.Name).HasMaxLength(80);
            category.HasIndex(c => c.Name).IsUnique();
        });
        model.Entity<Department>(department =>
        {
            department.ToTable("Departments");
            department.Property(d => d.Code).HasMaxLength(24);
            department.Property(d => d.Name).HasMaxLength(80);
            department.HasIndex(d => d.Code).IsUnique();
        });
        model.Entity<InventoryLocation>(location =>
        {
            location.ToTable("InventoryLocations", table => table.HasCheckConstraint("CK_InventoryLocations_Kind", """
                ("Kind" = 1 AND "DepartmentId" IS NULL) OR ("Kind" = 2 AND "DepartmentId" IS NOT NULL)
                """));
            location.Property(l => l.Code).HasMaxLength(24);
            location.Property(l => l.Name).HasMaxLength(80);
            location.HasIndex(l => l.Code).IsUnique();
            location.HasOne(l => l.Department).WithMany().HasForeignKey(l => l.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<Product>(product =>
        {
            product.ToTable("Products", table =>
            {
                table.HasCheckConstraint("CK_Products_CanonicalSku", """ "Sku" COLLATE "C" ~ '^[A-Z0-9][A-Z0-9-]{0,47}$' """);
                table.HasCheckConstraint("CK_Products_Money", """ "PurchasePriceKurus" >= 0 AND "SalePriceKurus" >= 0 """);
            });
            product.Property(p => p.Sku).HasMaxLength(48);
            product.Property(p => p.Name).HasMaxLength(160);
            product.Property(p => p.Brand).HasMaxLength(80);
            product.Property(p => p.Size).HasMaxLength(32);
            product.Property(p => p.Color).HasMaxLength(50);
            product.HasIndex(p => p.Sku).IsUnique();
            product.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<InventoryStock>(stock =>
        {
            stock.ToTable("InventoryStocks", table => table.HasCheckConstraint("CK_InventoryStocks_Balances",
                """ "OnHand" >= "Reserved" AND "Reserved" >= 0 AND "LowStockThreshold" >= 0 """));
            stock.HasKey(s => new { s.ProductId, s.LocationId });
            stock.HasOne(s => s.Product).WithMany().HasForeignKey(s => s.ProductId).OnDelete(DeleteBehavior.Restrict);
            stock.HasOne(s => s.Location).WithMany().HasForeignKey(s => s.LocationId).OnDelete(DeleteBehavior.Restrict);
            stock.Property<uint>("Version").IsRowVersion();
        });
        model.Entity<StockMovement>(movement =>
        {
            movement.ToTable("StockMovements", table => table.HasCheckConstraint("CK_StockMovements_Quantity", """
                "Before" >= 0 AND "After" >= 0 AND "Before"::bigint + "Delta" = "After" AND
                ("Kind" <> 1 OR ("Before" = 0 AND "ActorUserId" IS NULL))
                """));
            movement.Property(m => m.Reference).HasMaxLength(160);
            movement.HasIndex(m => m.Reference).IsUnique();
            movement.HasOne(m => m.Stock).WithMany().HasForeignKey(m => new { m.ProductId, m.LocationId })
                .OnDelete(DeleteBehavior.Restrict);
            movement.HasOne<User>().WithMany().HasForeignKey(m => m.ActorUserId).OnDelete(DeleteBehavior.Restrict);
        });
        model.Entity<AuditLog>(audit =>
        {
            audit.ToTable("AuditLogs");
            audit.Property(a => a.Action).HasMaxLength(80);
            audit.Property(a => a.Reference).HasMaxLength(160);
            audit.HasIndex(a => new { a.Action, a.Reference });
            audit.HasOne<User>().WithMany().HasForeignKey(a => a.ActorUserId).OnDelete(DeleteBehavior.Restrict);
            audit.HasOne<InventoryLocation>().WithMany().HasForeignKey(a => a.LocationId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
