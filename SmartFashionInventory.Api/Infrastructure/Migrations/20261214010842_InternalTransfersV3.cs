using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InternalTransfersV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.CreateTable(
                name: "StockRequests",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FromLocationId = table.Column<int>(type: "integer", nullable: false),
                    ToLocationId = table.Column<int>(type: "integer", nullable: false),
                    RequestedBy = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockRequests", x => x.Id);
                    table.CheckConstraint("CK_StockRequests_RouteState", "\"FromLocationId\" <> \"ToLocationId\" AND \"Status\" BETWEEN 1 AND 11");
                    table.ForeignKey(
                        name: "FK_StockRequests_InventoryLocations_FromLocationId",
                        column: x => x.FromLocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockRequests_InventoryLocations_ToLocationId",
                        column: x => x.ToLocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockRequests_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockRequestEvents",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestId = table.Column<int>(type: "integer", nullable: false),
                    ActorId = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Result = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockRequestEvents", x => x.Id);
                    table.CheckConstraint("CK_StockRequestEvents_Action", "\"Action\" BETWEEN 1 AND 11 AND \"Status\" BETWEEN 1 AND 11");
                    table.ForeignKey(
                        name: "FK_StockRequestEvents_StockRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockRequestEvents_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockRequestLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestId = table.Column<int>(type: "integer", nullable: false),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Requested = table.Column<int>(type: "integer", nullable: false),
                    Approved = table.Column<int>(type: "integer", nullable: false),
                    Shipped = table.Column<int>(type: "integer", nullable: false),
                    Received = table.Column<int>(type: "integer", nullable: false),
                    Cancelled = table.Column<int>(type: "integer", nullable: false),
                    Returned = table.Column<int>(type: "integer", nullable: false),
                    WrittenOff = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockRequestLines", x => x.Id);
                    table.CheckConstraint("CK_StockRequestLines_Quantities", "\"Requested\" BETWEEN 1 AND 100000 AND \"Approved\" BETWEEN 0 AND \"Requested\"\nAND \"Shipped\" >= 0 AND \"Cancelled\" >= 0 AND \"Shipped\"::bigint + \"Cancelled\" <= \"Approved\"\nAND \"Received\" >= 0 AND \"Returned\" >= 0 AND \"WrittenOff\" >= 0\nAND \"Received\"::bigint + \"Returned\" + \"WrittenOff\" <= \"Shipped\"");
                    table.ForeignKey(
                        name: "FK_StockRequestLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockRequestLines_StockRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransfers",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestId = table.Column<int>(type: "integer", nullable: false),
                    ShipmentId = table.Column<int>(type: "integer", nullable: true),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ActorId = table.Column<int>(type: "integer", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransfers", x => x.Id);
                    table.CheckConstraint("CK_StockTransfers_Shipment", "(\"Kind\" = 5 AND \"ShipmentId\" IS NULL) OR (\"Kind\" IN (6, 8, 9, 10) AND \"ShipmentId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_StockTransfers_StockRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_StockTransfers_ShipmentId",
                        column: x => x.ShipmentId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransfers_Users_ActorId",
                        column: x => x.ActorId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockTransferLines",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    StockTransferId = table.Column<int>(type: "integer", nullable: false),
                    RequestLineId = table.Column<int>(type: "integer", nullable: false),
                    ShipmentLineId = table.Column<int>(type: "integer", nullable: true),
                    Quantity = table.Column<int>(type: "integer", nullable: false),
                    Received = table.Column<int>(type: "integer", nullable: false),
                    Settled = table.Column<int>(type: "integer", nullable: false),
                    Reported = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockTransferLines", x => x.Id);
                    table.CheckConstraint("CK_StockTransferLines_Quantities", "\"Quantity\" BETWEEN 1 AND 100000 AND \"Received\" >= 0 AND \"Settled\" >= 0 AND \"Reported\" >= 0\nAND \"Received\"::bigint + \"Settled\" + \"Reported\" <= \"Quantity\"\nAND (\"ShipmentLineId\" IS NULL OR (\"Received\" = 0 AND \"Settled\" = 0 AND \"Reported\" = 0))");
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockRequestLines_RequestLineId",
                        column: x => x.RequestLineId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockRequestLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockTransferLines_ShipmentLineId",
                        column: x => x.ShipmentLineId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockTransferLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockTransferLines_StockTransfers_StockTransferId",
                        column: x => x.StockTransferId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockTransfers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Delegable", "OwnerOnly" },
                values: new object[,]
                {
                    { 12, "transfers.request", false, false },
                    { 13, "transfers.warehouse", false, false },
                    { 14, "transfers.review", true, false },
                    { 15, "transfers.resolve", false, true }
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 12, 1 },
                    { 13, 1 },
                    { 14, 1 },
                    { 15, 1 },
                    { 12, 3 },
                    { 13, 6 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3, 4, 5, 6) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL))\n AND (\"Kind\" <> 4 OR \"Delta\" < 0) AND (\"Kind\" NOT IN (5, 6) OR \"Delta\" > 0))");

            migrationBuilder.CreateIndex(
                name: "IX_StockRequestEvents_ActorId_Key",
                schema: "sfi_v3",
                table: "StockRequestEvents",
                columns: new[] { "ActorId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockRequestEvents_RequestId_Id",
                schema: "sfi_v3",
                table: "StockRequestEvents",
                columns: new[] { "RequestId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockRequestLines_ProductId",
                schema: "sfi_v3",
                table: "StockRequestLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockRequestLines_RequestId_ProductId",
                schema: "sfi_v3",
                table: "StockRequestLines",
                columns: new[] { "RequestId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockRequests_FromLocationId_Status_Id",
                schema: "sfi_v3",
                table: "StockRequests",
                columns: new[] { "FromLocationId", "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockRequests_Number",
                schema: "sfi_v3",
                table: "StockRequests",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockRequests_RequestedBy",
                schema: "sfi_v3",
                table: "StockRequests",
                column: "RequestedBy");

            migrationBuilder.CreateIndex(
                name: "IX_StockRequests_ToLocationId_Status_Id",
                schema: "sfi_v3",
                table: "StockRequests",
                columns: new[] { "ToLocationId", "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_RequestLineId",
                schema: "sfi_v3",
                table: "StockTransferLines",
                column: "RequestLineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_ShipmentLineId",
                schema: "sfi_v3",
                table: "StockTransferLines",
                column: "ShipmentLineId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransferLines_StockTransferId_RequestLineId",
                schema: "sfi_v3",
                table: "StockTransferLines",
                columns: new[] { "StockTransferId", "RequestLineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_ActorId",
                schema: "sfi_v3",
                table: "StockTransfers",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_RequestId_Kind_Reference",
                schema: "sfi_v3",
                table: "StockTransfers",
                columns: new[] { "RequestId", "Kind", "Reference" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockTransfers_ShipmentId",
                schema: "sfi_v3",
                table: "StockTransfers",
                column: "ShipmentId");
            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.check_transfer_route() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."InventoryLocations" WHERE "Id" = NEW."FromLocationId" AND "Kind" = 1)
                        OR NOT EXISTS (SELECT 1 FROM sfi_v3."InventoryLocations" WHERE "Id" = NEW."ToLocationId" AND "Kind" = 2) THEN
                        RAISE EXCEPTION 'Invalid stock request route' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_StockRequests_Route" BEFORE INSERT OR UPDATE OF "FromLocationId", "ToLocationId"
                    ON sfi_v3."StockRequests" FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_transfer_route();

                CREATE FUNCTION sfi_v3.check_transfer_batch_scope() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NEW."ShipmentId" IS NOT NULL AND NOT EXISTS (
                        SELECT 1 FROM sfi_v3."StockTransfers" s WHERE s."Id" = NEW."ShipmentId"
                        AND s."RequestId" = NEW."RequestId" AND s."Kind" = 5) THEN
                        RAISE EXCEPTION 'Shipment belongs to a different request' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_StockTransfers_Scope" BEFORE INSERT OR UPDATE
                    ON sfi_v3."StockTransfers" FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_transfer_batch_scope();

                CREATE FUNCTION sfi_v3.check_transfer_line_scope() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM sfi_v3."StockTransfers" t
                        JOIN sfi_v3."StockRequestLines" r ON r."Id" = NEW."RequestLineId" AND r."RequestId" = t."RequestId"
                        LEFT JOIN sfi_v3."StockTransferLines" s ON s."Id" = NEW."ShipmentLineId"
                            AND s."StockTransferId" = t."ShipmentId" AND s."RequestLineId" = r."Id"
                        WHERE t."Id" = NEW."StockTransferId"
                        AND ((t."Kind" = 5 AND NEW."ShipmentLineId" IS NULL) OR (t."Kind" <> 5 AND s."Id" IS NOT NULL))) THEN
                        RAISE EXCEPTION 'Invalid stock transfer line scope' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_StockTransferLines_Scope" BEFORE INSERT OR UPDATE
                    ON sfi_v3."StockTransferLines" FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_transfer_line_scope();

                CREATE FUNCTION sfi_v3.check_transfer_reservations() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                DECLARE source_id integer;
                DECLARE sku_id integer;
                BEGIN
                    IF TG_TABLE_NAME = 'StockRequestLines' THEN
                        IF TG_OP = 'DELETE' THEN
                            SELECT r."FromLocationId" INTO source_id FROM sfi_v3."StockRequests" r WHERE r."Id" = OLD."RequestId";
                            sku_id := OLD."ProductId";
                        ELSE
                            SELECT r."FromLocationId" INTO source_id FROM sfi_v3."StockRequests" r WHERE r."Id" = NEW."RequestId";
                            sku_id := NEW."ProductId";
                        END IF;
                    ELSIF TG_OP = 'DELETE' THEN
                        source_id := OLD."LocationId";
                        sku_id := OLD."ProductId";
                    ELSE
                        source_id := NEW."LocationId";
                        sku_id := NEW."ProductId";
                    END IF;
                    IF COALESCE((SELECT s."Reserved" FROM sfi_v3."InventoryStocks" s
                                 WHERE s."LocationId" = source_id AND s."ProductId" = sku_id), 0)
                       < COALESCE((SELECT SUM(l."Approved" - l."Shipped" - l."Cancelled") FROM sfi_v3."StockRequestLines" l
                                   JOIN sfi_v3."StockRequests" r ON r."Id" = l."RequestId"
                                   WHERE r."FromLocationId" = source_id AND l."ProductId" = sku_id), 0) THEN
                        RAISE EXCEPTION 'Stock reservations must cover all active requests' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_StockRequestLines_Reservations" AFTER INSERT OR UPDATE OR DELETE
                    ON sfi_v3."StockRequestLines" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                    EXECUTE FUNCTION sfi_v3.check_transfer_reservations();
                CREATE CONSTRAINT TRIGGER "TR_InventoryStocks_Reservations" AFTER INSERT OR UPDATE OR DELETE
                    ON sfi_v3."InventoryStocks" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                    EXECUTE FUNCTION sfi_v3.check_transfer_reservations();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_InventoryStocks_Reservations" ON sfi_v3."InventoryStocks";
                DROP TRIGGER "TR_StockRequestLines_Reservations" ON sfi_v3."StockRequestLines";
                DROP TRIGGER "TR_StockTransferLines_Scope" ON sfi_v3."StockTransferLines";
                DROP TRIGGER "TR_StockTransfers_Scope" ON sfi_v3."StockTransfers";
                DROP TRIGGER "TR_StockRequests_Route" ON sfi_v3."StockRequests";
                DROP FUNCTION sfi_v3.check_transfer_reservations();
                DROP FUNCTION sfi_v3.check_transfer_line_scope();
                DROP FUNCTION sfi_v3.check_transfer_batch_scope();
                DROP FUNCTION sfi_v3.check_transfer_route();
                """);
            migrationBuilder.DropTable(
                name: "StockRequestEvents",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StockTransferLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StockRequestLines",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StockTransfers",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StockRequests",
                schema: "sfi_v3");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 12, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 13, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 14, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 15, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 12, 3 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 13, 6 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 12);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 13);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 14);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 15);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL)))");
        }
    }
}
