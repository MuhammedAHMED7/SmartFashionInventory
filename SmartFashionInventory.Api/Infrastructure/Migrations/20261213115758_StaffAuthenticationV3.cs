using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SmartFashionInventory.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StaffAuthenticationV3 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM sfi_v3."Users" u WHERE u."RoleId" = 1
                        AND NOT EXISTS (SELECT 1 FROM sfi_v3."StoreAuthority" a WHERE a."ManagerUserId" = u."Id")
                    ) OR EXISTS (
                        SELECT 1 FROM sfi_v3."StoreAuthority" a JOIN sfi_v3."Users" u ON u."Id" = a."ManagerUserId"
                        WHERE u."RoleId" IS DISTINCT FROM 1 OR u."Status" <> 1
                    ) THEN
                        RAISE EXCEPTION 'Existing store authority is inconsistent';
                    END IF;
                END $$;

                CREATE FUNCTION sfi_v3.enforce_primary_manager()
                RETURNS trigger LANGUAGE plpgsql SET search_path = pg_catalog AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM sfi_v3."StoreAuthority") THEN
                        IF TG_TABLE_NAME = 'StoreAuthority'
                            OR EXISTS (SELECT 1 FROM sfi_v3."Users" WHERE "RoleId" = 1) THEN
                            RAISE EXCEPTION 'Store authority must identify its active primary manager'
                                USING ERRCODE = '23514', CONSTRAINT = 'CK_StoreAuthority_ActiveManager';
                        END IF;
                    ELSIF NOT EXISTS (
                        SELECT 1 FROM sfi_v3."StoreAuthority" a JOIN sfi_v3."Users" u ON u."Id" = a."ManagerUserId"
                            WHERE u."RoleId" = 1 AND u."Status" = 1
                    ) THEN
                        RAISE EXCEPTION 'Store authority must identify its active primary manager'
                            USING ERRCODE = '23514', CONSTRAINT = 'CK_StoreAuthority_ActiveManager';
                    END IF;
                    RETURN NULL;
                END $$;

                CREATE CONSTRAINT TRIGGER "TR_Users_PrimaryManager" AFTER INSERT OR UPDATE OR DELETE
                    ON sfi_v3."Users" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                    EXECUTE FUNCTION sfi_v3.enforce_primary_manager();
                CREATE CONSTRAINT TRIGGER "TR_StoreAuthority_PrimaryManager" AFTER INSERT OR UPDATE OR DELETE
                    ON sfi_v3."StoreAuthority" DEFERRABLE INITIALLY DEFERRED FOR EACH ROW
                    EXECUTE FUNCTION sfi_v3.enforce_primary_manager();
                """);

            migrationBuilder.AddColumn<int>(
                name: "FailedSignIns",
                schema: "sfi_v3",
                table: "Users",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LockExpiresAt",
                schema: "sfi_v3",
                table: "Users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RecoveryExpiresAt",
                schema: "sfi_v3",
                table: "StoreAuthority",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecoveryHash",
                schema: "sfi_v3",
                table: "StoreAuthority",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuthorityTransfers",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FromUserId = table.Column<int>(type: "integer", nullable: false),
                    ToUserId = table.Column<int>(type: "integer", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorityTransfers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AuthorityTransfers_Users_FromUserId",
                        column: x => x.FromUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuthorityTransfers_Users_ToUserId",
                        column: x => x.ToUserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmployeeRequestReviews",
                schema: "sfi_v3",
                columns: table => new
                {
                    RequestId = table.Column<int>(type: "integer", nullable: false),
                    ReviewerId = table.Column<int>(type: "integer", nullable: false),
                    Approve = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeRequestReviews", x => new { x.RequestId, x.ReviewerId });
                    table.ForeignKey(
                        name: "FK_EmployeeRequestReviews_EmployeeRequests_RequestId",
                        column: x => x.RequestId,
                        principalSchema: "sfi_v3",
                        principalTable: "EmployeeRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EmployeeRequestReviews_Users_ReviewerId",
                        column: x => x.ReviewerId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffSessions",
                schema: "sfi_v3",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    SecurityStamp = table.Column<Guid>(type: "uuid", nullable: false),
                    AccessHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    AccessExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    HardExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_StaffSessions_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "sfi_v3",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StaffSessionRefreshes",
                schema: "sfi_v3",
                columns: table => new
                {
                    Hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StaffSessionRefreshes", x => x.Hash);
                    table.ForeignKey(
                        name: "FK_StaffSessionRefreshes_StaffSessions_SessionId",
                        column: x => x.SessionId,
                        principalSchema: "sfi_v3",
                        principalTable: "StaffSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "Permissions",
                columns: new[] { "Id", "Code", "Delegable", "OwnerOnly" },
                values: new object[,]
                {
                    { 1, "requests.review", false, false },
                    { 2, "requests.recommend", false, false },
                    { 3, "employees.read", true, false },
                    { 4, "history.read", true, false },
                    { 5, "employees.manage", false, true },
                    { 6, "permissions.manage", false, true }
                });

            migrationBuilder.InsertData(
                schema: "sfi_v3",
                table: "RolePermissions",
                columns: new[] { "PermissionId", "RoleId" },
                values: new object[,]
                {
                    { 1, 1 },
                    { 3, 1 },
                    { 4, 1 },
                    { 5, 1 },
                    { 6, 1 },
                    { 1, 2 },
                    { 2, 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeRequests_RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                column: "RequestedLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthorityTransfers_CodeHash",
                schema: "sfi_v3",
                table: "AuthorityTransfers",
                column: "CodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuthorityTransfers_FromUserId",
                schema: "sfi_v3",
                table: "AuthorityTransfers",
                column: "FromUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AuthorityTransfers_ToUserId",
                schema: "sfi_v3",
                table: "AuthorityTransfers",
                column: "ToUserId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeRequestReviews_ReviewerId",
                schema: "sfi_v3",
                table: "EmployeeRequestReviews",
                column: "ReviewerId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffSessionRefreshes_SessionId",
                schema: "sfi_v3",
                table: "StaffSessionRefreshes",
                column: "SessionId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffSessions_AccessHash",
                schema: "sfi_v3",
                table: "StaffSessions",
                column: "AccessHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StaffSessions_UserId",
                schema: "sfi_v3",
                table: "StaffSessions",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_EmployeeRequests_InventoryLocations_RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests",
                column: "RequestedLocationId",
                principalSchema: "sfi_v3",
                principalTable: "InventoryLocations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER "TR_StoreAuthority_PrimaryManager" ON sfi_v3."StoreAuthority";
                DROP TRIGGER "TR_Users_PrimaryManager" ON sfi_v3."Users";
                DROP FUNCTION sfi_v3.enforce_primary_manager();
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_EmployeeRequests_InventoryLocations_RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests");

            migrationBuilder.DropTable(
                name: "AuthorityTransfers",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "EmployeeRequestReviews",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StaffSessionRefreshes",
                schema: "sfi_v3");

            migrationBuilder.DropTable(
                name: "StaffSessions",
                schema: "sfi_v3");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeRequests_RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests");

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 1, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 3, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 4, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 5, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 6, 1 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 1, 2 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "RolePermissions",
                keyColumns: new[] { "PermissionId", "RoleId" },
                keyValues: new object[] { 2, 2 });

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                schema: "sfi_v3",
                table: "Permissions",
                keyColumn: "Id",
                keyValue: 6);

            migrationBuilder.DropColumn(
                name: "FailedSignIns",
                schema: "sfi_v3",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "LockExpiresAt",
                schema: "sfi_v3",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RecoveryExpiresAt",
                schema: "sfi_v3",
                table: "StoreAuthority");

            migrationBuilder.DropColumn(
                name: "RecoveryHash",
                schema: "sfi_v3",
                table: "StoreAuthority");

            migrationBuilder.DropColumn(
                name: "RequestedLocationId",
                schema: "sfi_v3",
                table: "EmployeeRequests");
        }
    }
}
