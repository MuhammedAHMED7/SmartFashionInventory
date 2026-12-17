using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StoreSetupAndAdministrationV4 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StoreSettings",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    Phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    Address = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    Logo = table.Column<byte[]>(type: "bytea", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSettings", x => x.Id);
                    table.CheckConstraint("CK_StoreSettings_Logo", " \"Logo\" IS NULL OR octet_length(\"Logo\") BETWEEN 45 AND 1048576 ");
                    table.CheckConstraint("CK_StoreSettings_Name", " btrim(\"Name\") <> '' AND \"Version\" > 0 ");
                    table.CheckConstraint("CK_StoreSettings_Singleton", " \"Id\" = 1 ");
                });

            migrationBuilder.CreateTable(
                name: "StoreSetupGrant",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ConsumedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StoreSetupGrant", x => x.Id);
                    table.CheckConstraint("CK_StoreSetupGrant_Singleton", " \"Id\" = 1 ");
                    table.CheckConstraint("CK_StoreSetupGrant_State", "(\"CodeHash\" IS NULL AND \"ExpiresAt\" IS NULL AND \"ConsumedAt\" IS NOT NULL)\nOR (length(\"CodeHash\") = 64 AND \"CodeHash\" IS NOT NULL AND \"ExpiresAt\" IS NOT NULL AND \"ConsumedAt\" IS NULL)");
                });
            migrationBuilder.Sql("""
                CREATE FUNCTION sfi_v3.repair_pending_staff_notices(manager_id integer) RETURNS void
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = pg_catalog AS $body$
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM sfi_v3."StoreAuthority" a JOIN sfi_v3."Users" u ON u."Id" = a."ManagerUserId"
                        WHERE a."Id" = 1 AND u."Id" = manager_id AND u."RoleId" = 1 AND u."Status" = 1
                    ) THEN
                        RETURN;
                    END IF;

                    -- Repair older audit events that predate the outbox trigger.
                    INSERT INTO sfi_v3."NoticeOutbox" ("AuditId","Action","Reference","SiteId","CreatedAt","NextAttemptAt","Attempts")
                    SELECT a."Id",a."Action",a."Reference",a."LocationId",a."OccurredAt",a."OccurredAt",0
                    FROM sfi_v3."EmployeeRequests" r
                    CROSS JOIN LATERAL (
                        SELECT l.* FROM sfi_v3."AuditLogs" l
                        WHERE l."Action" = 'account-requested' AND l."Reference" = 'identity:' || r."ApplicantUserId"
                        ORDER BY l."Id" LIMIT 1
                    ) a
                    WHERE r."Status" = 0
                    ON CONFLICT ("AuditId") DO NOTHING;

                    -- Existing deferred trigger handles genuinely missing audit entries.
                    INSERT INTO sfi_v3."AuditLogs" ("Action","Reference","LocationId","OccurredAt")
                    SELECT 'account-requested', 'identity:' || r."ApplicantUserId", r."RequestedLocationId", r."RequestedAt"
                    FROM sfi_v3."EmployeeRequests" r
                    WHERE r."Status" = 0 AND NOT EXISTS (
                        SELECT 1 FROM sfi_v3."AuditLogs" a
                        WHERE a."Action" = 'account-requested' AND a."Reference" = 'identity:' || r."ApplicantUserId"
                    );

                    -- Wait for any in-flight materialization. The next statement sees the committed notice.
                    PERFORM o."Id" FROM sfi_v3."NoticeOutbox" o
                    JOIN sfi_v3."EmployeeRequests" r ON o."Reference" = 'identity:' || r."ApplicantUserId"
                    WHERE o."Action" = 'account-requested' AND r."Status" = 0
                    ORDER BY o."Id" FOR UPDATE OF o;

                    INSERT INTO sfi_v3."NotificationRecipients" ("NoticeId","UserId")
                    SELECT n."Id", manager_id FROM sfi_v3."Notifications" n
                    JOIN sfi_v3."EmployeeRequests" r ON r."ApplicantUserId" = n."OwnerId"
                    WHERE n."Kind" = 'account-requested' AND r."Status" = 0
                    ON CONFLICT ("NoticeId","UserId") DO NOTHING;
                END $body$;
                REVOKE ALL ON FUNCTION sfi_v3.repair_pending_staff_notices(integer) FROM PUBLIC;
                SELECT sfi_v3.repair_pending_staff_notices("ManagerUserId") FROM sfi_v3."StoreAuthority";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION sfi_v3.repair_pending_staff_notices(integer);");
            migrationBuilder.DropTable(
                name: "StoreSettings",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StoreSetupGrant",
                schema: "sfi_v3");
        }
    }
}
