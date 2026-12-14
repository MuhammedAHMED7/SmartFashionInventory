using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PurchasingSuppliersV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.CreateTable(
                name: "Suppliers",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Company = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    CompanyKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Contact = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TaxNumber = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    TaxOffice = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                    table.CheckConstraint("CK_Suppliers_Identity", "\"Code\" ~ '^[A-Z0-9][A-Z0-9_-]{1,29}$' AND length(btrim(\"Company\")) > 0\n  AND (\"TaxNumber\" IS NULL OR \"TaxNumber\" ~ '^[0-9]{10,11}$')");
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrders",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    SupplierId = table.Column<int>(type: "integer", nullable: false),
                    WarehouseId = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    ApprovedBy = table.Column<int>(type: "integer", nullable: true),
                    OrderDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ExpectedDate = table.Column<DateOnly>(type: "date", nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrders", x => x.Id);
                    table.CheckConstraint("CK_PurchaseOrders_StateDates", "\"Status\" BETWEEN 1 AND 8 AND (\"ExpectedDate\" IS NULL OR \"ExpectedDate\" >= \"OrderDate\")\nAND (\"Status\" NOT IN (3, 5, 6, 7) OR \"ApprovedBy\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_InventoryLocations_WarehouseId",
                        column: x => x.WarehouseId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Suppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalSchema: "sfi_v3",
                        principalTable: "Suppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_ApprovedBy",
                        column: x => x.ApprovedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrders_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseOrderLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Requested = table.Column<int>(type: "integer", nullable: false),
                    Approved = table.Column<int>(type: "integer", nullable: false),
                    Received = table.Column<int>(type: "integer", nullable: false),
                    Cancelled = table.Column<int>(type: "integer", nullable: false),
                    UnitCostKurus = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseOrderLines", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseOrderLines_OrderId_Id", x => new { x.OrderId, x.Id });
                    table.CheckConstraint("CK_PurchaseOrderLines_Quantities", "\"Requested\" BETWEEN 1 AND 100000 AND \"Approved\" BETWEEN 0 AND \"Requested\"\nAND \"Received\" >= 0 AND \"Cancelled\" >= 0 AND \"Received\"::bigint + \"Cancelled\" <= \"Approved\"\nAND \"UnitCostKurus\" BETWEEN 0 AND 1000000000");
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseOrderLines_PurchaseOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReceipts",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    SupplierId = table.Column<int>(type: "integer", nullable: false),
                    WarehouseId = table.Column<int>(type: "integer", nullable: false),
                    Document = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReceivedBy = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReceipts", x => x.Id);
                    table.UniqueConstraint("AK_PurchaseReceipts_OrderId_Id", x => new { x.OrderId, x.Id });
                    table.ForeignKey(
                        name: "FK_PurchaseReceipts_PurchaseOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReceipts_Users_ReceivedBy",
                        column: x => x.ReceivedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseEvents",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    ActorId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<Guid>(type: "uuid", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RecommendedApproval = table.Column<bool>(type: "boolean", nullable: true),
                    Document = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Differences = table.Column<string>(type: "text", nullable: true),
                    ReceiptId = table.Column<int>(type: "integer", nullable: true),
                    Result = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseEvents", x => x.Id);
                    table.CheckConstraint("CK_PurchaseEvents_Action", "\"Action\" BETWEEN 1 AND 10 AND \"Status\" BETWEEN 1 AND 8\nAND ((\"Action\" = 4) = (\"RecommendedApproval\" IS NOT NULL))\nAND ((\"Action\" = 8) = (\"ReceiptId\" IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_PurchaseEvents_PurchaseOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseEvents_PurchaseReceipts_OrderId_ReceiptId",
                        columns: x => new { x.OrderId, x.ReceiptId },
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseReceipts",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PurchaseReceiptLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReceiptId = table.Column<int>(type: "integer", nullable: false),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    OrderLineId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitCostKurus = table.Column<long>(type: "bigint", nullable: false),
                    MovementId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchaseReceiptLines", x => x.Id);
                    table.CheckConstraint("CK_PurchaseReceiptLines_QuantityCost", "\"Quantity\" BETWEEN 1 AND 100000 AND \"UnitCostKurus\" BETWEEN 0 AND 1000000000");
                    table.ForeignKey(
                        name: "FK_PurchaseReceiptLines_PurchaseOrderLines_OrderId_OrderLineId",
                        columns: x => new { x.OrderId, x.OrderLineId },
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseOrderLines",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReceiptLines_PurchaseReceipts_OrderId_ReceiptId",
                        columns: x => new { x.OrderId, x.ReceiptId },
                        principalSchema: "sfi_v3",
                        principalTable: "PurchaseReceipts",
                        principalColumns: new[] { "OrderId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchaseReceiptLines_StockMovements_MovementId",
                        column: x => x.MovementId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Delegable", "OwnerOnly" },
                values: new object[,]
                {
                    { 16, "purchases.manage", false, false },
                    { 17, "purchases.review", true, false },
                    { 18, "purchases.receive", false, false },
                    { 19, "purchases.decide", false, true }
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 16, 1 },
                    { 18, 1 },
                    { 19, 1 },
                    { 18, 6 },
                    { 16, 7 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3, 4, 5, 6, 7) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL))\n AND (\"Kind\" <> 4 OR \"Delta\" < 0) AND (\"Kind\" NOT IN (5, 6, 7) OR \"Delta\" > 0))");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseEvents_ActorId_Key",
                schema: "sfi_v3",
                table: "PurchaseEvents",
                columns: new[] { "ActorId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseEvents_OrderId_Action_Document",
                schema: "sfi_v3",
                table: "PurchaseEvents",
                columns: new[] { "OrderId", "Action", "Document" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseEvents_OrderId_Id",
                schema: "sfi_v3",
                table: "PurchaseEvents",
                columns: new[] { "OrderId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseEvents_OrderId_ReceiptId",
                schema: "sfi_v3",
                table: "PurchaseEvents",
                columns: new[] { "OrderId", "ReceiptId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_OrderId_ProductId",
                schema: "sfi_v3",
                table: "PurchaseOrderLines",
                columns: new[] { "OrderId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrderLines_ProductId",
                schema: "sfi_v3",
                table: "PurchaseOrderLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_ApprovedBy",
                schema: "sfi_v3",
                table: "PurchaseOrders",
                column: "ApprovedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_CreatedBy",
                schema: "sfi_v3",
                table: "PurchaseOrders",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_Number",
                schema: "sfi_v3",
                table: "PurchaseOrders",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_SupplierId_OrderDate_Id",
                schema: "sfi_v3",
                table: "PurchaseOrders",
                columns: new[] { "SupplierId", "OrderDate", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_WarehouseId_Status_OrderDate_Id",
                schema: "sfi_v3",
                table: "PurchaseOrders",
                columns: new[] { "WarehouseId", "Status", "OrderDate", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceiptLines_MovementId",
                schema: "sfi_v3",
                table: "PurchaseReceiptLines",
                column: "MovementId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceiptLines_OrderId_OrderLineId",
                schema: "sfi_v3",
                table: "PurchaseReceiptLines",
                columns: new[] { "OrderId", "OrderLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceiptLines_OrderId_ReceiptId",
                schema: "sfi_v3",
                table: "PurchaseReceiptLines",
                columns: new[] { "OrderId", "ReceiptId" });

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceiptLines_ReceiptId_OrderLineId",
                schema: "sfi_v3",
                table: "PurchaseReceiptLines",
                columns: new[] { "ReceiptId", "OrderLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceipts_ReceivedBy",
                schema: "sfi_v3",
                table: "PurchaseReceipts",
                column: "ReceivedBy");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseReceipts_SupplierId_Document",
                schema: "sfi_v3",
                table: "PurchaseReceipts",
                columns: new[] { "SupplierId", "Document" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Code",
                schema: "sfi_v3",
                table: "Suppliers",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_IsActive_CompanyKey_Id",
                schema: "sfi_v3",
                table: "Suppliers",
                columns: new[] { "IsActive", "CompanyKey", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_TaxNumber",
                schema: "sfi_v3",
                table: "Suppliers",
                column: "TaxNumber",
                unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.check_purchase_receipt() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."PurchaseOrders" o
                        JOIN sfi_v3."InventoryLocations" l ON l."Id" = o."WarehouseId" AND l."Kind" = 1
                        WHERE o."Id" = NEW."OrderId" AND o."WarehouseId" = NEW."WarehouseId" AND o."SupplierId" = NEW."SupplierId"
                          AND o."Status" IN (5, 6, 7)) THEN
                        RAISE EXCEPTION 'Invalid purchase receipt scope' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_PurchaseReceipts_Scope" BEFORE INSERT ON sfi_v3."PurchaseReceipts"
                    FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_purchase_receipt();

                CREATE FUNCTION sfi_v3.check_purchase_receipt_movement() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."PurchaseReceiptLines" r
                        JOIN sfi_v3."PurchaseReceipts" h ON h."Id" = r."ReceiptId"
                        JOIN sfi_v3."PurchaseOrderLines" l ON l."Id" = r."OrderLineId"
                        JOIN sfi_v3."StockMovements" m ON m."Id" = r."MovementId"
                        WHERE r."Id" = NEW."Id" AND r."UnitCostKurus" = l."UnitCostKurus"
                          AND m."Kind" = 7 AND m."ProductId" = l."ProductId" AND m."LocationId" = h."WarehouseId"
                          AND m."Delta" = r."Quantity" AND m."ActorUserId" = h."ReceivedBy"
                          AND m."RecordedTransaction" = pg_current_xact_id()) THEN
                        RAISE EXCEPTION 'Receipt requires its purchase stock movement in the same transaction' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_PurchaseReceiptLines_Movement" AFTER INSERT ON sfi_v3."PurchaseReceiptLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_purchase_receipt_movement();

                CREATE FUNCTION sfi_v3.check_purchase_totals() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                DECLARE line_id integer;
                BEGIN
                    IF TG_TABLE_NAME = 'PurchaseReceiptLines' THEN
                        line_id := NEW."OrderLineId";
                    ELSE
                        line_id := NEW."Id";
                    END IF;
                    IF EXISTS (SELECT 1 FROM sfi_v3."PurchaseOrderLines" l WHERE l."Id" = line_id
                        AND l."Received" <> COALESCE((SELECT SUM(r."Quantity") FROM sfi_v3."PurchaseReceiptLines" r
                            WHERE r."OrderLineId" = line_id), 0)) THEN
                        RAISE EXCEPTION 'Purchase receipt total does not match its batches' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_PurchaseOrderLines_Received" AFTER INSERT OR UPDATE ON sfi_v3."PurchaseOrderLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_purchase_totals();
                CREATE CONSTRAINT TRIGGER "TR_PurchaseReceiptLines_Received" AFTER INSERT ON sfi_v3."PurchaseReceiptLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_purchase_totals();

                CREATE FUNCTION sfi_v3.protect_purchase_order_line() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM sfi_v3."PurchaseOrders" o WHERE o."Id" = OLD."OrderId" AND o."Status" <> 1) THEN
                        IF TG_OP = 'DELETE' THEN
                            RAISE EXCEPTION 'Submitted purchase lines cannot be deleted' USING ERRCODE = '23514';
                        END IF;
                        IF NEW."Requested" <> OLD."Requested" OR NEW."UnitCostKurus" <> OLD."UnitCostKurus"
                            OR NEW."ProductId" <> OLD."ProductId" OR NEW."OrderId" <> OLD."OrderId" THEN
                            RAISE EXCEPTION 'Submitted purchase quantities and prices are immutable' USING ERRCODE = '23514';
                        END IF;
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_PurchaseOrderLines_Protect" BEFORE UPDATE OR DELETE ON sfi_v3."PurchaseOrderLines"
                    FOR EACH ROW EXECUTE FUNCTION sfi_v3.protect_purchase_order_line();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_PurchaseOrderLines_Protect" ON sfi_v3."PurchaseOrderLines";
                DROP TRIGGER "TR_PurchaseReceiptLines_Received" ON sfi_v3."PurchaseReceiptLines";
                DROP TRIGGER "TR_PurchaseOrderLines_Received" ON sfi_v3."PurchaseOrderLines";
                DROP TRIGGER "TR_PurchaseReceiptLines_Movement" ON sfi_v3."PurchaseReceiptLines";
                DROP TRIGGER "TR_PurchaseReceipts_Scope" ON sfi_v3."PurchaseReceipts";
                DROP FUNCTION sfi_v3.protect_purchase_order_line();
                DROP FUNCTION sfi_v3.check_purchase_totals();
                DROP FUNCTION sfi_v3.check_purchase_receipt_movement();
                DROP FUNCTION sfi_v3.check_purchase_receipt();
                """);
            migrationBuilder.DropTable(
                name: "PurchaseEvents",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "PurchaseReceiptLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "PurchaseOrderLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "PurchaseReceipts",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "PurchaseOrders",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Suppliers",
                schema: "sfi_v3");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 17);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 16, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 18, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 19, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 18, 6 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 16, 7 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 16);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 18);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 19);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3, 4, 5, 6) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL))\n AND (\"Kind\" <> 4 OR \"Delta\" < 0) AND (\"Kind\" NOT IN (5, 6) OR \"Delta\" > 0))");
        }
    }
}
