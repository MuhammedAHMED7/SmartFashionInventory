using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class NotificationsReportsV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NoticeOutbox",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AuditId = table.Column<int>(type: "integer", nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    SiteId = table.Column<int>(type: "integer", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MaterializedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    ErrorCode = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NoticeOutbox", x => x.Id);
                    table.CheckConstraint("CK_NoticeOutbox_Attempts", "\"Attempts\" >= 0 AND (\"CompletedAt\" IS NULL OR \"MaterializedAt\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_NoticeOutbox_AuditLogs_AuditId",
                        column: x => x.AuditId,
                        principalSchema: "sfi_v3",
                        principalTable: "AuditLogs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OutboxId = table.Column<int>(type: "integer", nullable: false),
                    Audience = table.Column<int>(type: "integer", nullable: false),
                    DocumentId = table.Column<int>(type: "integer", nullable: false),
                    OwnerId = table.Column<int>(type: "integer", nullable: true),
                    PrimarySite = table.Column<int>(type: "integer", nullable: true),
                    SecondarySite = table.Column<int>(type: "integer", nullable: true),
                    Kind = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Body = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Reference = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    Path = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: true),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                    table.CheckConstraint("CK_Notifications_Kind", "\"Level\" BETWEEN 1 AND 5 AND \"Audience\" BETWEEN 1 AND 9");
                    table.ForeignKey(
                        name: "FK_Notifications_NoticeOutbox_OutboxId",
                        column: x => x.OutboxId,
                        principalSchema: "sfi_v3",
                        principalTable: "NoticeOutbox",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationRecipients",
                schema: "sfi_v3",
                columns: table => new
                {
                    NoticeId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationRecipients", x => new { x.NoticeId, x.UserId });
                    table.ForeignKey(
                        name: "FK_NotificationRecipients_Notifications_NoticeId",
                        column: x => x.NoticeId,
                        principalSchema: "sfi_v3",
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotificationRecipients_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NoticeOutbox_AuditId",
                schema: "sfi_v3",
                table: "NoticeOutbox",
                column: "AuditId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NoticeOutbox_NextAttemptAt_Id",
                schema: "sfi_v3",
                table: "NoticeOutbox",
                columns: new[] { "NextAttemptAt", "Id" },
                filter: " \"CompletedAt\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRecipients_Unread",
                schema: "sfi_v3",
                table: "NotificationRecipients",
                columns: new[] { "UserId", "NoticeId" },
                filter: " \"ReadAt\" IS NULL ");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRecipients_UserId_NoticeId",
                schema: "sfi_v3",
                table: "NotificationRecipients",
                columns: new[] { "UserId", "NoticeId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_Audience_PrimarySite_Id",
                schema: "sfi_v3",
                table: "Notifications",
                columns: new[] { "Audience", "PrimarySite", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CreatedAt_Id",
                schema: "sfi_v3",
                table: "Notifications",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_OutboxId",
                schema: "sfi_v3",
                table: "Notifications",
                column: "OutboxId",
                unique: true);
            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.enqueue_audit_notice() RETURNS trigger
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog AS $$
                DECLARE kind text := NEW."Action";
                BEGIN
                    IF kind NOT IN (
                        'account-requested','request-approval-recommended','request-rejection-recommended',
                        'request-approved','request-rejected','employee-assigned','employee-suspended','employee-reactivated',
                        'inventory-adjustment-requested','inventory-adjustment-approved','inventory-adjustment-rejected',
                        'transfer-create','transfer-submit','transfer-decide','transfer-prepare','transfer-ship','transfer-receive',
                        'transfer-reportdifference','transfer-cancel','purchase-submit','purchase-recommend','purchase-approve',
                        'purchase-reject','purchase-receive','purchase-reportdifference','sales-send','sales-confirm','sales-review-required',
                        'sales-cancel','sales-reject','sales-openreturn','sales-recommendreturn','sales-approvereturn','sales-rejectreturn') THEN
                        RETURN NULL;
                    END IF;
                    IF kind = 'transfer-decide' THEN
                        SELECT CASE r."Status" WHEN 5 THEN 'transfer-rejected' WHEN 4 THEN 'transfer-part-approved' ELSE 'transfer-approved' END
                            INTO kind FROM sfi_v3."StockRequests" r WHERE r."Number"=NEW."Reference";
                    ELSIF kind = 'transfer-ship' AND EXISTS (
                        SELECT 1 FROM sfi_v3."StockRequestLines" l JOIN sfi_v3."StockRequests" r ON r."Id"=l."RequestId"
                        WHERE r."Number"=NEW."Reference" AND l."Approved" > l."Shipped"+l."Cancelled") THEN
                        kind:='transfer-ship-partial';
                    ELSIF kind = 'transfer-receive' AND EXISTS (
                        SELECT 1 FROM sfi_v3."StockRequests" r WHERE r."Number"=NEW."Reference" AND r."Status"=9) THEN
                        kind:='transfer-receive-partial';
                    ELSIF kind = 'purchase-receive' AND EXISTS (
                        SELECT 1 FROM sfi_v3."PurchaseOrders" o WHERE o."Number"=NEW."Reference" AND o."Status"=6) THEN
                        kind:='purchase-receive-partial';
                    END IF;
                    INSERT INTO sfi_v3."NoticeOutbox" ("AuditId","Action","Reference","SiteId","CreatedAt","NextAttemptAt","Attempts")
                    VALUES (NEW."Id", COALESCE(kind, NEW."Action"), NEW."Reference", NEW."LocationId", NEW."OccurredAt", NEW."OccurredAt", 0);
                    RETURN NULL;
                END $$;
                CREATE CONSTRAINT TRIGGER "TR_AuditLogs_Notices" AFTER INSERT ON sfi_v3."AuditLogs"
                    DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION sfi_v3.enqueue_audit_notice();

                CREATE FUNCTION sfi_v3.enqueue_low_stock_notice() RETURNS trigger
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog AS $$
                BEGIN
                    IF OLD."OnHand"-OLD."Reserved" > OLD."LowStockThreshold" AND
                       NEW."OnHand"-NEW."Reserved" <= NEW."LowStockThreshold" THEN
                        INSERT INTO sfi_v3."NoticeOutbox" ("Action","Reference","SiteId","CreatedAt","NextAttemptAt","Attempts")
                        VALUES ('inventory-low', 'inventory:product:'||NEW."ProductId", NEW."LocationId", statement_timestamp(), statement_timestamp(),0);
                    END IF;
                    RETURN NULL;
                END $$;
                CREATE TRIGGER "TR_InventoryStocks_Critical" AFTER UPDATE OF "OnHand","Reserved","LowStockThreshold" ON sfi_v3."InventoryStocks"
                    FOR EACH ROW EXECUTE FUNCTION sfi_v3.enqueue_low_stock_notice();
                REVOKE ALL ON FUNCTION sfi_v3.enqueue_audit_notice(),sfi_v3.enqueue_low_stock_notice() FROM PUBLIC;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_InventoryStocks_Critical" ON sfi_v3."InventoryStocks";
                DROP TRIGGER "TR_AuditLogs_Notices" ON sfi_v3."AuditLogs";
                DROP FUNCTION sfi_v3.enqueue_low_stock_notice();
                DROP FUNCTION sfi_v3.enqueue_audit_notice();
                """);
            migrationBuilder.DropTable(
                name: "NotificationRecipients",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "Notifications",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "NoticeOutbox",
                schema: "sfi_v3");
        }
    }
}
