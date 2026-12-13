using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FoundationV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sfi_v3");

            migrationBuilder.CreateTable(
                name: "Categories",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Departments",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Departments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Permissions",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    OwnerOnly = table.Column<bool>(type: "boolean", nullable: false),
                    Delegable = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Permissions", x => x.Id);
                    table.CheckConstraint("CK_Permissions_Delegation", " NOT (\"OwnerOnly\" AND \"Delegable\") ");
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Products",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Sku = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Brand = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Size = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Color = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: false),
                    PurchasePriceKurus = table.Column<long>(type: "bigint", nullable: false),
                    SalePriceKurus = table.Column<long>(type: "bigint", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_CanonicalSku", " \"Sku\" COLLATE \"C\" ~ '^[A-Z0-9][A-Z0-9-]{0,47}$' ");
                    table.CheckConstraint("CK_Products_Money", " \"PurchasePriceKurus\" >= 0 AND \"SalePriceKurus\" >= 0 ");
                    table.ForeignKey(
                        name: "FK_Products_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "sfi_v3",
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryLocations",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    DepartmentId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryLocations", x => x.Id);
                    table.CheckConstraint("CK_InventoryLocations_Kind", "(\"Kind\" = 1 AND \"DepartmentId\" IS NULL) OR (\"Kind\" = 2 AND \"DepartmentId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_InventoryLocations_Departments_DepartmentId",
                        column: x => x.DepartmentId,
                        principalSchema: "sfi_v3",
                        principalTable: "Departments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RolePermissions",
                schema: "sfi_v3",
                columns: table => new
                {
                    RoleId = table.Column<int>(type: "integer", nullable: false),
                    PermissionId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePermissions", x => new { x.RoleId, x.PermissionId });
                    table.ForeignKey(
                        name: "FK_RolePermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "sfi_v3",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RolePermissions_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "sfi_v3",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DisplayName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Username = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NormalizedUsername = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    WorkEmail = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    PasswordHash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RoleId = table.Column<int>(type: "integer", nullable: true),
                    SecurityStamp = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                    table.CheckConstraint("CK_Users_ActiveManager", " \"RoleId\" IS DISTINCT FROM 1 OR \"Status\" = 1 ");
                    table.CheckConstraint("CK_Users_ActiveRole", " \"Status\" <> 1 OR \"RoleId\" IS NOT NULL ");
                    table.CheckConstraint("CK_Users_Identity", " btrim(\"NormalizedUsername\") <> '' AND btrim(\"DisplayName\") <> '' AND btrim(\"PasswordHash\") <> '' ");
                    table.CheckConstraint("CK_Users_Status", " \"Status\" BETWEEN 0 AND 3 ");
                    table.ForeignKey(
                        name: "FK_Users_Roles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "sfi_v3",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InventoryStocks",
                schema: "sfi_v3",
                columns: table => new
                {
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: false),
                    OnHand = table.Column<int>(type: "integer", nullable: false),
                    Reserved = table.Column<int>(type: "integer", nullable: false),
                    LowStockThreshold = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryStocks", x => new { x.ProductId, x.LocationId });
                    table.CheckConstraint("CK_InventoryStocks_Balances", " \"OnHand\" >= \"Reserved\" AND \"Reserved\" >= 0 AND \"LowStockThreshold\" >= 0 ");
                    table.ForeignKey(
                        name: "FK_InventoryStocks_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryStocks_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AuditLogs",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ActorUserId = table.Column<int>(type: "integer", nullable: true),
                    LocationId = table.Column<int>(type: "integer", nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuditLogs_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditLogs_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeRequests",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ApplicantUserId = table.Column<int>(type: "integer", nullable: false),
                    RequestedRoleId = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    DecidedByUserId = table.Column<int>(type: "integer", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeRequests", x => x.Id);
                    table.CheckConstraint("CK_EmployeeRequests_Decision", "(\"Status\" = 0 AND \"DecidedByUserId\" IS NULL AND \"DecidedAt\" IS NULL) OR\n(\"Status\" IN (1, 2) AND \"DecidedByUserId\" IS NOT NULL AND \"DecidedAt\" IS NOT NULL AND \"DecidedAt\" >= \"RequestedAt\")");
                    table.CheckConstraint("CK_EmployeeRequests_NoManager", " \"RequestedRoleId\" <> 1 ");
                    table.ForeignKey(
                        name: "FK_EmployeeRequests_Roles_RequestedRoleId",
                        column: x => x.RequestedRoleId,
                        principalSchema: "sfi_v3",
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeRequests_Users_ApplicantUserId",
                        column: x => x.ApplicantUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeRequests_Users_DecidedByUserId",
                        column: x => x.DecidedByUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StoreAuthority",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    ManagerUserId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreAuthority", x => x.Id);
                    table.CheckConstraint("CK_StoreAuthority_Singleton", " \"Id\" = 1 ");
                    table.ForeignKey(
                        name: "FK_StoreAuthority_Users_ManagerUserId",
                        column: x => x.ManagerUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserLocationAssignments",
                schema: "sfi_v3",
                columns: table => new
                {
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserLocationAssignments", x => new { x.UserId, x.LocationId });
                    table.ForeignKey(
                        name: "FK_UserLocationAssignments_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserLocationAssignments_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserPermissions",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    PermissionId = table.Column<int>(type: "integer", nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: true),
                    GrantedByUserId = table.Column<int>(type: "integer", nullable: false),
                    GrantedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPermissions", x => x.Id);
                    table.CheckConstraint("CK_UserPermissions_Grantor", " \"UserId\" <> \"GrantedByUserId\" ");
                    table.CheckConstraint("CK_UserPermissions_Times", "(\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"GrantedAt\") AND\n(\"RevokedAt\" IS NULL OR \"RevokedAt\" >= \"GrantedAt\")");
                    table.ForeignKey(
                        name: "FK_UserPermissions_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Permissions_PermissionId",
                        column: x => x.PermissionId,
                        principalSchema: "sfi_v3",
                        principalTable: "Permissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_GrantedByUserId",
                        column: x => x.GrantedByUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UserPermissions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockMovements",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: false),
                    Reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Before = table.Column<int>(type: "integer", nullable: false),
                    Delta = table.Column<int>(type: "integer", nullable: false),
                    After = table.Column<int>(type: "integer", nullable: false),
                    ActorUserId = table.Column<int>(type: "integer", nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockMovements", x => x.Id);
                    table.CheckConstraint("CK_StockMovements_Quantity", "\"Before\" >= 0 AND \"After\" >= 0 AND \"Before\"::bigint + \"Delta\" = \"After\" AND\n(\"Kind\" <> 1 OR (\"Before\" = 0 AND \"ActorUserId\" IS NULL))");
                    table.ForeignKey(
                        name: "FK_StockMovements_InventoryStocks_ProductId_LocationId",
                        columns: x => new { x.ProductId, x.LocationId },
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryStocks",
                        principalColumns: new[] { "ProductId", "LocationId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockMovements_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Roles",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { 1, "manager", "Mağaza Yöneticisi" },
                    { 2, "assistant-manager", "Yönetici Yardımcısı" },
                    { 3, "department-supervisor", "Reyon Sorumlusu" },
                    { 4, "salesperson", "Satıcı" },
                    { 5, "cashier", "Kasiyer" },
                    { 6, "warehouse-supervisor", "Depo Sorumlusu" },
                    { 7, "purchasing-officer", "Satın Alma Görevlisi" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Action_Reference",
                schema: "sfi_v3",
                table: "AuditLogs",
                columns: new[] { "Action", "Reference" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_ActorUserId",
                schema: "sfi_v3",
                table: "AuditLogs",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_LocationId",
                schema: "sfi_v3",
                table: "AuditLogs",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                schema: "sfi_v3",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Departments_Code",
                schema: "sfi_v3",
                table: "Departments",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeRequests_ApplicantUserId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                column: "ApplicantUserId",
                unique: true,
                filter: " \"Status\" = 0 ");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeRequests_DecidedByUserId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                column: "DecidedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeRequests_RequestedRoleId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                column: "RequestedRoleId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLocations_Code",
                schema: "sfi_v3",
                table: "InventoryLocations",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryLocations_DepartmentId",
                schema: "sfi_v3",
                table: "InventoryLocations",
                column: "DepartmentId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStocks_LocationId",
                schema: "sfi_v3",
                table: "InventoryStocks",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_Permissions_Code",
                schema: "sfi_v3",
                table: "Permissions",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_CategoryId",
                schema: "sfi_v3",
                table: "Products",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Sku",
                schema: "sfi_v3",
                table: "Products",
                column: "Sku",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RolePermissions_PermissionId",
                schema: "sfi_v3",
                table: "RolePermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "IX_Roles_Code",
                schema: "sfi_v3",
                table: "Roles",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ActorUserId",
                schema: "sfi_v3",
                table: "StockMovements",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_ProductId_LocationId",
                schema: "sfi_v3",
                table: "StockMovements",
                columns: new[] { "ProductId", "LocationId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_Reference",
                schema: "sfi_v3",
                table: "StockMovements",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StoreAuthority_ManagerUserId",
                schema: "sfi_v3",
                table: "StoreAuthority",
                column: "ManagerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserLocationAssignments_LocationId",
                schema: "sfi_v3",
                table: "UserLocationAssignments",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_GrantedByUserId",
                schema: "sfi_v3",
                table: "UserPermissions",
                column: "GrantedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_LocationId",
                schema: "sfi_v3",
                table: "UserPermissions",
                column: "LocationId");

            migrationBuilder.CreateIndex(
                name: "IX_UserPermissions_PermissionId",
                schema: "sfi_v3",
                table: "UserPermissions",
                column: "PermissionId");

            migrationBuilder.CreateIndex(
                name: "UX_UserPermissions_OpenGlobal",
                schema: "sfi_v3",
                table: "UserPermissions",
                columns: new[] { "UserId", "PermissionId" },
                unique: true,
                filter: " \"RevokedAt\" IS NULL AND \"LocationId\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "UX_UserPermissions_OpenLocation",
                schema: "sfi_v3",
                table: "UserPermissions",
                columns: new[] { "UserId", "PermissionId", "LocationId" },
                unique: true,
                filter: " \"RevokedAt\" IS NULL AND \"LocationId\" IS NOT NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_Users_NormalizedUsername",
                schema: "sfi_v3",
                table: "Users",
                column: "NormalizedUsername",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_OnePrimaryManager",
                schema: "sfi_v3",
                table: "Users",
                column: "RoleId",
                unique: true,
                filter: " \"RoleId\" = 1 ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditLogs",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "EmployeeRequests",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "RolePermissions",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StockMovements",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StoreAuthority",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "UserLocationAssignments",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "UserPermissions",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "InventoryStocks",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Permissions",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Users",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "InventoryLocations",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Products",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Roles",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Departments",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Categories",
                schema: "sfi_v3");
        }
    }
}
