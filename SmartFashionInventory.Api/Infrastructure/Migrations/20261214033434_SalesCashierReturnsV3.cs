using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SalesCashierReturnsV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.CreateTable(
                name: "SaleOrders",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: false),
                    SellerId = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleOrders", x => x.Id);
                    table.CheckConstraint("CK_SaleOrders_State", " \"Status\" BETWEEN 1 AND 6 ");
                    table.ForeignKey(
                        name: "FK_SaleOrders_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleOrders_Users_SellerId",
                        column: x => x.SellerId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RegisterSales",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    CashierId = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    GrossKurus = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegisterSales", x => x.Id);
                    table.CheckConstraint("CK_RegisterSales_Total", " \"GrossKurus\" >= 0 ");
                    table.ForeignKey(
                        name: "FK_RegisterSales_SaleOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "SaleOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegisterSales_Users_CashierId",
                        column: x => x.CashierId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleOrderLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    QuotedKurus = table.Column<long>(type: "bigint", nullable: false),
                    QuotedOnHand = table.Column<int>(type: "integer", nullable: false),
                    QuotedReserved = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleOrderLines", x => x.Id);
                    table.CheckConstraint("CK_SaleOrderLines_Quote", "\"Quantity\" BETWEEN 1 AND 10000 AND \"QuotedKurus\" BETWEEN 0 AND 100000000000\nAND \"QuotedOnHand\" >= \"QuotedReserved\" AND \"QuotedReserved\" >= 0");
                    table.ForeignKey(
                        name: "FK_SaleOrderLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleOrderLines_SaleOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "SaleOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RegisterSaleLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Sku = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Size = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Color = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    UnitKurus = table.Column<long>(type: "bigint", nullable: false),
                    MovementId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RegisterSaleLines", x => x.Id);
                    table.UniqueConstraint("AK_RegisterSaleLines_SaleId_Id", x => new { x.SaleId, x.Id });
                    table.CheckConstraint("CK_RegisterSaleLines_Amounts", "\"Quantity\" BETWEEN 1 AND 10000 AND \"UnitKurus\" BETWEEN 0 AND 100000000000");
                    table.ForeignKey(
                        name: "FK_RegisterSaleLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegisterSaleLines_RegisterSales_SaleId",
                        column: x => x.SaleId,
                        principalSchema: "sfi_v3",
                        principalTable: "RegisterSales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RegisterSaleLines_StockMovements_MovementId",
                        column: x => x.MovementId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleRefunds",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    DecidedBy = table.Column<int>(type: "integer", nullable: true),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleRefunds", x => x.Id);
                    table.UniqueConstraint("AK_SaleRefunds_SaleId_Id", x => new { x.SaleId, x.Id });
                    table.CheckConstraint("CK_SaleRefunds_Decision", "(\"Status\" = 1 AND \"DecidedBy\" IS NULL AND \"Number\" IS NULL)\nOR (\"Status\" = 2 AND \"DecidedBy\" IS NOT NULL AND \"Number\" IS NOT NULL)\nOR (\"Status\" = 3 AND \"DecidedBy\" IS NOT NULL AND \"Number\" IS NULL)");
                    table.ForeignKey(
                        name: "FK_SaleRefunds_RegisterSales_SaleId",
                        column: x => x.SaleId,
                        principalSchema: "sfi_v3",
                        principalTable: "RegisterSales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleRefunds_Users_CreatedBy",
                        column: x => x.CreatedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleRefunds_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleSlips",
                schema: "sfi_v3",
                columns: table => new
                {
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    Number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    StoreName = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Seller = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Cashier = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Location = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleSlips", x => x.SaleId);
                    table.ForeignKey(
                        name: "FK_SaleSlips_RegisterSales_SaleId",
                        column: x => x.SaleId,
                        principalSchema: "sfi_v3",
                        principalTable: "RegisterSales",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleRefundLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RefundId = table.Column<int>(type: "integer", nullable: false),
                    SaleId = table.Column<int>(type: "integer", nullable: false),
                    SaleLineId = table.Column<int>(type: "integer", nullable: false),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Condition = table.Column<int>(type: "integer", nullable: false),
                    MovementId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleRefundLines", x => x.Id);
                    table.CheckConstraint("CK_SaleRefundLines_Condition", "\"Quantity\" BETWEEN 1 AND 10000 AND \"Condition\" IN (1, 2)");
                    table.ForeignKey(
                        name: "FK_SaleRefundLines_RegisterSaleLines_SaleId_SaleLineId",
                        columns: x => new { x.SaleId, x.SaleLineId },
                        principalSchema: "sfi_v3",
                        principalTable: "RegisterSaleLines",
                        principalColumns: new[] { "SaleId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleRefundLines_SaleRefunds_SaleId_RefundId",
                        columns: x => new { x.SaleId, x.RefundId },
                        principalSchema: "sfi_v3",
                        principalTable: "SaleRefunds",
                        principalColumns: new[] { "SaleId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SaleRefundLines_StockMovements_MovementId",
                        column: x => x.MovementId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesEvents",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    RefundId = table.Column<int>(type: "integer", nullable: true),
                    ActorId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<Guid>(type: "uuid", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Recommendation = table.Column<bool>(type: "boolean", nullable: true),
                    Result = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesEvents", x => x.Id);
                    table.CheckConstraint("CK_SalesEvents_Action", "\"Action\" BETWEEN 1 AND 10 AND ((\"Action\" >= 7) = (\"RefundId\" IS NOT NULL))\nAND ((\"Action\" = 8) = (\"Recommendation\" IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_SalesEvents_SaleOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sfi_v3",
                        principalTable: "SaleOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesEvents_SaleRefunds_RefundId",
                        column: x => x.RefundId,
                        principalSchema: "sfi_v3",
                        principalTable: "SaleRefunds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SalesEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Delegable", "OwnerOnly" },
                values: new object[,]
                {
                    { 20, "sales.request", false, false },
                    { 21, "sales.checkout", false, false },
                    { 22, "sales.review", true, false },
                    { 23, "sales.return.decide", false, true }
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 23, 1 },
                    { 20, 4 },
                    { 21, 5 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" BETWEEN 2 AND 10 AND \"ActorUserId\" IS NOT NULL AND \"Reason\" IS NOT NULL AND length(btrim(\"Reason\")) > 0\n AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL))\n AND (((\"Kind\" = 10) AND \"Delta\" = 0) OR (\"Kind\" <> 10 AND \"Delta\" <> 0))\n AND (\"Kind\" NOT IN (4, 8) OR \"Delta\" < 0) AND (\"Kind\" NOT IN (5, 6, 7, 9) OR \"Delta\" > 0))");

            migrationBuilder.CreateIndex(
                name: "IX_RegisterSaleLines_MovementId",
                schema: "sfi_v3",
                table: "RegisterSaleLines",
                column: "MovementId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegisterSaleLines_ProductId",
                schema: "sfi_v3",
                table: "RegisterSaleLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_RegisterSaleLines_SaleId_ProductId",
                schema: "sfi_v3",
                table: "RegisterSaleLines",
                columns: new[] { "SaleId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RegisterSales_CashierId",
                schema: "sfi_v3",
                table: "RegisterSales",
                column: "CashierId");

            migrationBuilder.CreateIndex(
                name: "IX_RegisterSales_OrderId",
                schema: "sfi_v3",
                table: "RegisterSales",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleOrderLines_OrderId_ProductId",
                schema: "sfi_v3",
                table: "SaleOrderLines",
                columns: new[] { "OrderId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleOrderLines_ProductId",
                schema: "sfi_v3",
                table: "SaleOrderLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleOrders_LocationId_Status_UpdatedAt_Id",
                schema: "sfi_v3",
                table: "SaleOrders",
                columns: new[] { "LocationId", "Status", "UpdatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleOrders_Number",
                schema: "sfi_v3",
                table: "SaleOrders",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleOrders_SellerId_UpdatedAt_Id",
                schema: "sfi_v3",
                table: "SaleOrders",
                columns: new[] { "SellerId", "UpdatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefundLines_MovementId",
                schema: "sfi_v3",
                table: "SaleRefundLines",
                column: "MovementId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefundLines_RefundId_SaleLineId_Condition",
                schema: "sfi_v3",
                table: "SaleRefundLines",
                columns: new[] { "RefundId", "SaleLineId", "Condition" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefundLines_SaleId_RefundId",
                schema: "sfi_v3",
                table: "SaleRefundLines",
                columns: new[] { "SaleId", "RefundId" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefundLines_SaleId_SaleLineId",
                schema: "sfi_v3",
                table: "SaleRefundLines",
                columns: new[] { "SaleId", "SaleLineId" });

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_CreatedBy",
                schema: "sfi_v3",
                table: "SaleRefunds",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_DecidedBy",
                schema: "sfi_v3",
                table: "SaleRefunds",
                column: "DecidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_Number",
                schema: "sfi_v3",
                table: "SaleRefunds",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleRefunds_Status_CreatedAt_Id",
                schema: "sfi_v3",
                table: "SaleRefunds",
                columns: new[] { "Status", "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesEvents_ActorId_Key",
                schema: "sfi_v3",
                table: "SalesEvents",
                columns: new[] { "ActorId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SalesEvents_OrderId_RefundId_Id",
                schema: "sfi_v3",
                table: "SalesEvents",
                columns: new[] { "OrderId", "RefundId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_SalesEvents_RefundId",
                schema: "sfi_v3",
                table: "SalesEvents",
                column: "RefundId");

            migrationBuilder.CreateIndex(
                name: "IX_SaleSlips_Number",
                schema: "sfi_v3",
                table: "SaleSlips",
                column: "Number",
                unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.verify_retail_sale() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."SaleOrders" o
                            JOIN sfi_v3."InventoryLocations" l ON l."Id"=o."LocationId" AND l."Kind"=2
                            JOIN sfi_v3."SaleSlips" p ON p."SaleId"=NEW."Id"
                            WHERE o."Id"=NEW."OrderId" AND o."Status"=4) OR
                         (SELECT count(*) FROM sfi_v3."RegisterSaleLines" l WHERE l."SaleId"=NEW."Id") <>
                         (SELECT count(*) FROM sfi_v3."SaleOrderLines" l WHERE l."OrderId"=NEW."OrderId") OR
                         NEW."GrossKurus" IS DISTINCT FROM
                            (SELECT SUM(l."Quantity" * l."UnitKurus") FROM sfi_v3."RegisterSaleLines" l WHERE l."SaleId"=NEW."Id") THEN
                        RAISE EXCEPTION 'Retail sale must have its original lines, total and slip' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_RegisterSales_Slip" AFTER INSERT ON sfi_v3."RegisterSales"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.verify_retail_sale();

                CREATE FUNCTION sfi_v3.verify_retail_sale_movement() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."RegisterSales" s
                        JOIN sfi_v3."SaleOrders" o ON o."Id"=s."OrderId"
                        JOIN sfi_v3."SaleOrderLines" l ON l."OrderId"=o."Id" AND l."ProductId"=NEW."ProductId"
                        JOIN sfi_v3."StockMovements" m ON m."Id"=NEW."MovementId"
                        WHERE s."Id"=NEW."SaleId" AND l."Quantity"=NEW."Quantity" AND l."QuotedKurus"=NEW."UnitKurus"
                        AND m."Kind"=8 AND m."Delta"=-NEW."Quantity" AND m."ProductId"=NEW."ProductId"
                        AND m."LocationId"=o."LocationId" AND m."ActorUserId"=s."CashierId"
                        AND m."RecordedTransaction"=pg_current_xact_id()) THEN
                        RAISE EXCEPTION 'Retail line requires its same-transaction stock movement' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_RegisterSaleLines_Movement" AFTER INSERT ON sfi_v3."RegisterSaleLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.verify_retail_sale_movement();

                CREATE FUNCTION sfi_v3.verify_retail_refund() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                DECLARE refund_id integer;
                DECLARE refund_state integer;
                BEGIN
                    IF TG_TABLE_NAME='SaleRefunds' THEN refund_id:=NEW."Id";
                    ELSE refund_id:=NEW."RefundId"; END IF;
                    SELECT r."Status" INTO refund_state FROM sfi_v3."SaleRefunds" r WHERE r."Id"=refund_id;
                    IF refund_state<>2 THEN
                        IF EXISTS (SELECT 1 FROM sfi_v3."SaleRefundLines" l WHERE l."RefundId"=refund_id AND l."MovementId" IS NOT NULL) THEN
                            RAISE EXCEPTION 'Only an approved refund may post stock' USING ERRCODE = '23514';
                        END IF;
                        RETURN NULL;
                    END IF;
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."SaleRefundLines" l WHERE l."RefundId"=refund_id)
                        OR EXISTS (SELECT 1 FROM sfi_v3."SaleRefundLines" l
                            JOIN sfi_v3."SaleRefunds" r ON r."Id"=l."RefundId"
                            JOIN sfi_v3."RegisterSaleLines" s ON s."Id"=l."SaleLineId"
                            JOIN sfi_v3."RegisterSales" a ON a."Id"=r."SaleId"
                            JOIN sfi_v3."SaleOrders" o ON o."Id"=a."OrderId"
                            WHERE r."Id"=refund_id AND (
                                NOT EXISTS (SELECT 1 FROM sfi_v3."StockMovements" m WHERE m."Id"=l."MovementId"
                                    AND m."ProductId"=s."ProductId" AND m."LocationId"=o."LocationId"
                                    AND m."ActorUserId"=r."DecidedBy" AND m."RecordedTransaction"=pg_current_xact_id()
                                    AND ((l."Condition"=1 AND m."Kind"=9 AND m."Delta"=l."Quantity")
                                        OR (l."Condition"=2 AND m."Kind"=10 AND m."Delta"=0)))
                                OR s."Quantity" < (SELECT SUM(l2."Quantity") FROM sfi_v3."SaleRefundLines" l2
                                    JOIN sfi_v3."SaleRefunds" r2 ON r2."Id"=l2."RefundId" AND r2."Status"=2
                                    WHERE l2."SaleLineId"=s."Id"))) THEN
                        RAISE EXCEPTION 'Refund movements or quantities do not match the original sale' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_SaleRefunds_Stock" AFTER INSERT OR UPDATE ON sfi_v3."SaleRefunds"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.verify_retail_refund();
                CREATE CONSTRAINT TRIGGER "TR_SaleRefundLines_Stock" AFTER INSERT OR UPDATE ON sfi_v3."SaleRefundLines"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.verify_retail_refund();

                CREATE FUNCTION sfi_v3.verify_retail_movement_owner() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NEW."Kind"=8 AND NOT EXISTS (SELECT 1 FROM sfi_v3."RegisterSaleLines" l WHERE l."MovementId"=NEW."Id")
                       OR NEW."Kind" IN (9,10) AND NOT EXISTS (SELECT 1 FROM sfi_v3."SaleRefundLines" l WHERE l."MovementId"=NEW."Id") THEN
                        RAISE EXCEPTION 'Retail movement has no sale or approved-return line' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_StockMovements_Retail" AFTER INSERT ON sfi_v3."StockMovements"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW."Kind" IN (8,9,10))
                    EXECUTE FUNCTION sfi_v3.verify_retail_movement_owner();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_StockMovements_Retail" ON sfi_v3."StockMovements";
                DROP TRIGGER "TR_SaleRefundLines_Stock" ON sfi_v3."SaleRefundLines";
                DROP TRIGGER "TR_SaleRefunds_Stock" ON sfi_v3."SaleRefunds";
                DROP TRIGGER "TR_RegisterSaleLines_Movement" ON sfi_v3."RegisterSaleLines";
                DROP TRIGGER "TR_RegisterSales_Slip" ON sfi_v3."RegisterSales";
                DROP FUNCTION sfi_v3.verify_retail_movement_owner();
                DROP FUNCTION sfi_v3.verify_retail_refund();
                DROP FUNCTION sfi_v3.verify_retail_sale_movement();
                DROP FUNCTION sfi_v3.verify_retail_sale();
                """);
            migrationBuilder.DropTable(
                name: "SaleOrderLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "SaleRefundLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "SalesEvents",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "SaleSlips",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "RegisterSaleLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "SaleRefunds",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "RegisterSales",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "SaleOrders",
                schema: "sfi_v3");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 22);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 23, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 20, 4 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 21, 5 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 20);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 21);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 23);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3, 4, 5, 6, 7) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL))\n AND (\"Kind\" <> 4 OR \"Delta\" < 0) AND (\"Kind\" NOT IN (5, 6, 7) OR \"Delta\" > 0))");
        }
    }
}
