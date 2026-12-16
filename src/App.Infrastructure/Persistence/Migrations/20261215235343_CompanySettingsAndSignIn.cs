using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CompanySettingsAndSignIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_tenants_financial_year_start_month",
                table: "tenants");

            migrationBuilder.DropIndex(
                name: "ix_members_tenant_id_auth0_id",
                table: "members");

            migrationBuilder.DropColumn(
                name: "financial_year_start_month",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "time_zone",
                table: "tenants");

            migrationBuilder.DropColumn(
                name: "auth0_id",
                table: "members");

            migrationBuilder.CreateTable(
                name: "company_settings",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    financial_year_start_month = table.Column<int>(type: "integer", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_company_settings", x => x.tenant_id);
                    table.CheckConstraint("ck_company_settings_financial_year_start_month", "financial_year_start_month between 1 and 12");
                    table.ForeignKey(
                        name: "fk_company_settings_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_company_settings_members_tenant_id_updated_by",
                        columns: x => new { x.tenant_id, x.updated_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_company_settings_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_weekly_off",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    day_of_week = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_company_weekly_off", x => new { x.tenant_id, x.from_month });
                    table.CheckConstraint("ck_company_weekly_off_day_of_week", "day_of_week between 0 and 6");
                    table.CheckConstraint("ck_company_weekly_off_from_month", "extract(day from from_month) = 1");
                    table.ForeignKey(
                        name: "fk_company_weekly_off_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_company_weekly_off_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "logins",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    normalized_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    failed_count = table.Column<int>(type: "integer", nullable: false),
                    locked_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_logins", x => x.id);
                    table.ForeignKey(
                        name: "fk_logins_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_logins_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "login_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    login_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_login_sessions", x => x.id);
                    table.ForeignKey(
                        name: "fk_login_sessions_logins_login_id",
                        column: x => x.login_id,
                        principalTable: "logins",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_company_settings_tenant_id_created_by",
                table: "company_settings",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_company_settings_tenant_id_updated_by",
                table: "company_settings",
                columns: new[] { "tenant_id", "updated_by" });

            migrationBuilder.CreateIndex(
                name: "ix_company_weekly_off_tenant_id_created_by",
                table: "company_weekly_off",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_login_sessions_login_id",
                table: "login_sessions",
                column: "login_id");

            migrationBuilder.CreateIndex(
                name: "ix_logins_normalized_email",
                table: "logins",
                column: "normalized_email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_logins_tenant_id_member_id",
                table: "logins",
                columns: new[] { "tenant_id", "member_id" },
                unique: true);

            // REQ-SETUP-001: the two company-owned tables get the tenant-isolation policy in the same migration.
            // Settings are edited, never deleted, so no delete grant.
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("company_settings", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("company_weekly_off", "select, insert, update"));

            // REQ-PLAT-003: logins and login_sessions are platform tables (the sign-in directory). Sign-in reads them
            // before the company is known, so they have no company policy. The application may read, add and
            // update, never delete.
            migrationBuilder.Sql($"""
                grant select, insert, update on logins to {RowLevelSecurity.AppRole};
                grant select, insert, update on login_sessions to {RowLevelSecurity.AppRole};
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "company_settings");

            migrationBuilder.DropTable(
                name: "company_weekly_off");

            migrationBuilder.DropTable(
                name: "login_sessions");

            migrationBuilder.DropTable(
                name: "logins");

            migrationBuilder.AddColumn<int>(
                name: "financial_year_start_month",
                table: "tenants",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "time_zone",
                table: "tenants",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "auth0_id",
                table: "members",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_tenants_financial_year_start_month",
                table: "tenants",
                sql: "financial_year_start_month between 1 and 12");

            migrationBuilder.CreateIndex(
                name: "ix_members_tenant_id_auth0_id",
                table: "members",
                columns: new[] { "tenant_id", "auth0_id" },
                unique: true,
                filter: "auth0_id is not null and deleted_at is null");
        }
    }
}
