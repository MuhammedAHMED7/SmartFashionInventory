using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CatalogInventoryV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_InventoryStocks_LocationId",
                schema: "sfi_v3",
                table: "InventoryStocks");

            migrationBuilder.AddColumn<string>(
                name: "Document",
                schema: "sfi_v3",
                table: "StockMovements",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                schema: "sfi_v3",
                table: "StockMovements",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Barcode",
                schema: "sfi_v3",
                table: "Products",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BrandOptionId",
                schema: "sfi_v3",
                table: "Products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ColorOptionId",
                schema: "sfi_v3",
                table: "Products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAt",
                schema: "sfi_v3",
                table: "Products",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "sfi_v3",
                table: "Products",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                schema: "sfi_v3",
                table: "Products",
                type: "character varying(320)",
                maxLength: 320,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ProductType",
                schema: "sfi_v3",
                table: "Products",
                type: "character varying(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "SizeOptionId",
                schema: "sfi_v3",
                table: "Products",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StyleCode",
                schema: "sfi_v3",
                table: "Products",
                type: "character varying(48)",
                maxLength: 48,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "UpdatedAt",
                schema: "sfi_v3",
                table: "Products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                schema: "sfi_v3",
                table: "Products",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                schema: "sfi_v3",
                table: "Categories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "NameKey",
                schema: "sfi_v3",
                table: "Categories",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "CatalogValues",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NameKey = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogValues", x => x.Id);
                    table.CheckConstraint("CK_CatalogValues_Kind", "\"Kind\" BETWEEN 1 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "InventoryAdjustments",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    LocationId = table.Column<int>(type: "integer", nullable: false),
                    Delta = table.Column<int>(type: "integer", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Document = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OriginalMovementId = table.Column<int>(type: "integer", nullable: true),
                    ExpectedVersion = table.Column<long>(type: "bigint", nullable: false),
                    RequestKey = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestedBy = table.Column<int>(type: "integer", nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    DecidedBy = table.Column<int>(type: "integer", nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecisionKey = table.Column<Guid>(type: "uuid", nullable: true),
                    DecisionReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    MovementId = table.Column<int>(type: "integer", nullable: true),
                    ResultOnHand = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InventoryAdjustments", x => x.Id);
                    table.CheckConstraint("CK_InventoryAdjustments_Decision", "\"Delta\" <> 0 AND \"ExpectedVersion\" BETWEEN 0 AND 4294967295 AND\n((\"Status\" = 0 AND \"DecidedBy\" IS NULL AND \"DecidedAt\" IS NULL AND \"DecisionKey\" IS NULL AND \"DecisionReason\" IS NULL AND \"MovementId\" IS NULL AND \"ResultOnHand\" IS NULL)\nOR (\"Status\" IN (1, 2) AND \"DecidedBy\" IS NOT NULL AND \"DecidedAt\" IS NOT NULL AND \"DecisionKey\" IS NOT NULL AND \"DecisionReason\" IS NOT NULL\nAND ((\"Status\" = 1 AND \"MovementId\" IS NOT NULL AND \"ResultOnHand\" >= 0 AND \"ResultOnHand\" IS NOT NULL)\n   OR (\"Status\" = 2 AND \"MovementId\" IS NULL AND \"ResultOnHand\" IS NULL))))");
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_InventoryLocations_LocationId",
                        column: x => x.LocationId,
                        principalSchema: "sfi_v3",
                        principalTable: "InventoryLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_StockMovements_MovementId",
                        column: x => x.MovementId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_StockMovements_OriginalMovementId",
                        column: x => x.OriginalMovementId,
                        principalSchema: "sfi_v3",
                        principalTable: "StockMovements",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_Users_DecidedBy",
                        column: x => x.DecidedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InventoryAdjustments_Users_RequestedBy",
                        column: x => x.RequestedBy,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProductImages",
                schema: "sfi_v3",
                columns: table => new
                {
                    ProductId = table.Column<int>(type: "integer", nullable: false),
                    Png = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductImages", x => x.ProductId);
                    table.CheckConstraint("CK_ProductImages_Length", "octet_length(\"Png\") BETWEEN 45 AND 1048576");
                    table.ForeignKey(
                        name: "FK_ProductImages_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "sfi_v3",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Delegable", "OwnerOnly" },
                values: new object[,]
                {
                    { 7, "catalog.read", true, false },
                    { 8, "inventory.read", true, false },
                    { 9, "inventory.propose", false, false },
                    { 10, "catalog.manage", false, true },
                    { 11, "inventory.approve", false, true }
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 7, 1 },
                    { 8, 1 },
                    { 9, 1 },
                    { 10, 1 },
                    { 11, 1 },
                    { 7, 3 },
                    { 8, 3 },
                    { 9, 3 },
                    { 7, 4 },
                    { 8, 4 },
                    { 7, 5 },
                    { 8, 5 },
                    { 7, 6 },
                    { 8, 6 },
                    { 9, 6 },
                    { 7, 7 },
                    { 8, 7 }
                });

            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.catalog_key(value text) RETURNS text
                LANGUAGE sql IMMUTABLE STRICT SET search_path = pg_catalog
                AS $$ SELECT upper(translate(normalize(btrim(value), NFKC), 'iışüöçğ', 'İIŞÜÖÇĞ')) $$;

                UPDATE sfi_v3."Categories" SET "NameKey" = sfi_v3.catalog_key("Name"), "IsActive" = true;
                INSERT INTO sfi_v3."CatalogValues" ("Kind", "Name", "NameKey", "IsActive")
                SELECT "Kind", min("Name"), sfi_v3.catalog_key("Name"), true
                FROM (
                    SELECT 1 AS "Kind", "Brand" AS "Name" FROM sfi_v3."Products" UNION ALL
                    SELECT 2, "Size" FROM sfi_v3."Products" UNION ALL
                    SELECT 3, "Color" FROM sfi_v3."Products"
                ) AS names GROUP BY "Kind", sfi_v3.catalog_key("Name");

                INSERT INTO sfi_v3."CatalogValues" ("Kind", "Name", "NameKey", "IsActive")
                SELECT 2, sample, sfi_v3.catalog_key(sample), true FROM unnest(ARRAY['38','42','Tek Beden']) AS sample
                WHERE NOT EXISTS (SELECT 1 FROM sfi_v3."CatalogValues" WHERE "Kind" = 2 AND "NameKey" = sfi_v3.catalog_key(sample));

                UPDATE sfi_v3."Products" p
                SET "BrandOptionId" = (SELECT "Id" FROM sfi_v3."CatalogValues" WHERE "Kind" = 1 AND "NameKey" = sfi_v3.catalog_key(p."Brand")),
                    "SizeOptionId" = (SELECT "Id" FROM sfi_v3."CatalogValues" WHERE "Kind" = 2 AND "NameKey" = sfi_v3.catalog_key(p."Size")),
                    "ColorOptionId" = (SELECT "Id" FROM sfi_v3."CatalogValues" WHERE "Kind" = 3 AND "NameKey" = sfi_v3.catalog_key(p."Color")),
                    "NameKey" = sfi_v3.catalog_key(p."Name"),
                    "StyleCode" = CASE WHEN p."Sku" ~ '^DEMO-[EKC]-[0-9]{2}$'
                        THEN left(p."Sku", 6) || '-MODEL-' || lpad((((right(p."Sku", 2)::integer - 1) % 6) + 1)::text, 2, '0')
                            || '-' || upper(left(md5(p."Brand"), 8))
                        ELSE p."Sku" END,
                    "ProductType" = CASE WHEN p."Sku" ~ '^DEMO-[EKC]-[0-9]{2}$' THEN split_part(p."Name", ' ', 2) ELSE '' END,
                    "Barcode" = CASE WHEN p."Sku" ~ '^DEMO-[EKC]-[0-9]{2}$' THEN '2' || lpad(p."Id"::text, 12, '0') END,
                    "Description" = CASE WHEN p."Sku" ~ '^DEMO-[EKC]-[0-9]{2}$' THEN 'Örnek mağaza ürünü.' END,
                    "CreatedAt" = COALESCE((SELECT min("OccurredAt") FROM sfi_v3."StockMovements" WHERE "ProductId" = p."Id"), CURRENT_TIMESTAMP);

                INSERT INTO sfi_v3."ProductImages" ("ProductId", "Png")
                SELECT "Id", decode('89504e470d0a1a0a0000000d4948445200000040000000400802000000250be6890000008649444154789cedcfc10dc2301405c154923668943e234514c01dc4c511591c46daabbfdf2c8f7d9bba255f00502f00a81700d40b00ea0500f502807a01c0d0b3fb7a7be9fc0b005300debff9d471c0d86580cb00be17401d401d401d401d401d40dd21c099b0b125000000000000000000000000ff06f89d00ea00ea00ea00ea00eaa6073c018800578defd41d9e0000000049454e44ae426082', 'hex')
                FROM sfi_v3."Products" WHERE "Sku" IN ('DEMO-E-01', 'DEMO-K-01', 'DEMO-C-01');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_LocationId_OccurredAt_Id",
                schema: "sfi_v3",
                table: "StockMovements",
                columns: new[] { "LocationId", "OccurredAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements",
                column: "OriginalMovementId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements",
                sql: "\"Kind\" = 1 OR\n(\"Kind\" IN (2, 3) AND \"Delta\" <> 0 AND \"ActorUserId\" IS NOT NULL AND\n length(btrim(\"Reason\")) > 0 AND \"Reason\" IS NOT NULL AND ((\"Kind\" = 3) = (\"OriginalMovementId\" IS NOT NULL)))");

            migrationBuilder.CreateIndex(
                name: "IX_Products_Barcode",
                schema: "sfi_v3",
                table: "Products",
                column: "Barcode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_BrandOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "BrandOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_ColorOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "ColorOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_NameKey",
                schema: "sfi_v3",
                table: "Products",
                column: "NameKey");

            migrationBuilder.CreateIndex(
                name: "IX_Products_SizeOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "SizeOptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_StyleCode_SizeOptionId_ColorOptionId",
                schema: "sfi_v3",
                table: "Products",
                columns: new[] { "StyleCode", "SizeOptionId", "ColorOptionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStocks_LocationId_ProductId",
                schema: "sfi_v3",
                table: "InventoryStocks",
                columns: new[] { "LocationId", "ProductId" });

            migrationBuilder.CreateIndex(
                name: "IX_Categories_NameKey",
                schema: "sfi_v3",
                table: "Categories",
                column: "NameKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogValues_Kind_NameKey",
                schema: "sfi_v3",
                table: "CatalogValues",
                columns: new[] { "Kind", "NameKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_DecidedBy_DecisionKey",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                columns: new[] { "DecidedBy", "DecisionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_LocationId_Status_Id",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                columns: new[] { "LocationId", "Status", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_MovementId",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                column: "MovementId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_OriginalMovementId",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                column: "OriginalMovementId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_ProductId",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryAdjustments_RequestedBy_RequestKey",
                schema: "sfi_v3",
                table: "InventoryAdjustments",
                columns: new[] { "RequestedBy", "RequestKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_CatalogValues_BrandOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "BrandOptionId",
                principalSchema: "sfi_v3",
                principalTable: "CatalogValues",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_CatalogValues_ColorOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "ColorOptionId",
                principalSchema: "sfi_v3",
                principalTable: "CatalogValues",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_CatalogValues_SizeOptionId",
                schema: "sfi_v3",
                table: "Products",
                column: "SizeOptionId",
                principalSchema: "sfi_v3",
                principalTable: "CatalogValues",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_StockMovements_OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements",
                column: "OriginalMovementId",
                principalSchema: "sfi_v3",
                principalTable: "StockMovements",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.check_catalog_reference_kinds() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF (NEW."BrandOptionId" IS NOT NULL AND NOT EXISTS
                          (SELECT 1 FROM sfi_v3."CatalogValues" WHERE "Id" = NEW."BrandOptionId" AND "Kind" = 1))
                       OR (NEW."SizeOptionId" IS NOT NULL AND NOT EXISTS
                          (SELECT 1 FROM sfi_v3."CatalogValues" WHERE "Id" = NEW."SizeOptionId" AND "Kind" = 2))
                       OR (NEW."ColorOptionId" IS NOT NULL AND NOT EXISTS
                          (SELECT 1 FROM sfi_v3."CatalogValues" WHERE "Id" = NEW."ColorOptionId" AND "Kind" = 3)) THEN
                        RAISE EXCEPTION 'Wrong catalog reference kind' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END $$;
                CREATE TRIGGER "TR_Products_CatalogKinds" BEFORE INSERT OR UPDATE OF "BrandOptionId", "SizeOptionId", "ColorOptionId"
                  ON sfi_v3."Products" FOR EACH ROW EXECUTE FUNCTION sfi_v3.check_catalog_reference_kinds();

                CREATE FUNCTION sfi_v3.reject_movement_changes() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    RAISE EXCEPTION 'Historical stock movements are immutable' USING ERRCODE = '23514';
                END $$;
                CREATE TRIGGER "TR_StockMovements_Immutable" BEFORE UPDATE OR DELETE
                  ON sfi_v3."StockMovements" FOR EACH ROW EXECUTE FUNCTION sfi_v3.reject_movement_changes();

                ALTER TABLE sfi_v3."StockMovements" ADD COLUMN "RecordedTransaction" xid8;
                ALTER TABLE sfi_v3."StockMovements" ALTER COLUMN "RecordedTransaction" SET DEFAULT pg_current_xact_id();

                CREATE FUNCTION sfi_v3.verify_stock_movement() RETURNS trigger
                LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                DECLARE before_count integer := 0;
                BEGIN
                    IF TG_OP = 'UPDATE' THEN
                        before_count := OLD."OnHand";
                    END IF;
                    IF NEW."OnHand" <> before_count AND NOT EXISTS (
                       SELECT 1 FROM sfi_v3."StockMovements" m
                       WHERE m."ProductId" = NEW."ProductId" AND m."LocationId" = NEW."LocationId"
                         AND m."Before" = before_count AND m."After" = NEW."OnHand"
                         AND m."RecordedTransaction" = pg_current_xact_id()) THEN
                        RAISE EXCEPTION 'Stock change requires a movement in the same transaction' USING ERRCODE = '23514';
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_InventoryStocks_Movement" AFTER INSERT OR UPDATE
                  ON sfi_v3."InventoryStocks" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                  EXECUTE FUNCTION sfi_v3.verify_stock_movement();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_InventoryStocks_Movement" ON sfi_v3."InventoryStocks";
                DROP TRIGGER "TR_StockMovements_Immutable" ON sfi_v3."StockMovements";
                DROP TRIGGER "TR_Products_CatalogKinds" ON sfi_v3."Products";
                DROP FUNCTION sfi_v3.verify_stock_movement();
                ALTER TABLE sfi_v3."StockMovements" DROP COLUMN "RecordedTransaction";
                DROP FUNCTION sfi_v3.reject_movement_changes();
                DROP FUNCTION sfi_v3.check_catalog_reference_kinds();
                DROP FUNCTION sfi_v3.catalog_key(text);
                """);
            migrationBuilder.DropForeignKey(
                name: "FK_Products_CatalogValues_BrandOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_CatalogValues_ColorOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_CatalogValues_SizeOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_StockMovements_OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "CatalogValues",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "InventoryAdjustments",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "ProductImages",
                schema: "sfi_v3");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_LocationId_OccurredAt_Id",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Adjustment",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Products_Barcode",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_BrandOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_ColorOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_NameKey",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_SizeOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Products_StyleCode_SizeOptionId_ColorOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_InventoryStocks_LocationId_ProductId",
                schema: "sfi_v3",
                table: "InventoryStocks");

            migrationBuilder.DropIndex(
                name: "IX_Categories_NameKey",
                schema: "sfi_v3",
                table: "Categories");

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 9, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 10, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 11, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 3 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 3 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 9, 3 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 4 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 4 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 5 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 5 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 6 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 6 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 9, 6 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 7, 7 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 8, 7 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 7);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 8);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 9);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 10);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 11);

            migrationBuilder.DropColumn(
                name: "Document",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "OriginalMovementId",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "Reason",
                schema: "sfi_v3",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "Barcode",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "BrandOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ColorOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "NameKey",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ProductType",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "SizeOptionId",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "StyleCode",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "xmin",
                schema: "sfi_v3",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IsActive",
                schema: "sfi_v3",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "NameKey",
                schema: "sfi_v3",
                table: "Categories");

            migrationBuilder.CreateIndex(
                name: "IX_InventoryStocks_LocationId",
                schema: "sfi_v3",
                table: "InventoryStocks",
                column: "LocationId");
        }
    }
}
