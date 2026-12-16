using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TeamsAndPods : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_teams_tenant_id_name",
                table: "teams");

            migrationBuilder.DropCheckConstraint(
                name: "ck_teams_team_type",
                table: "teams");

            migrationBuilder.DropIndex(
                name: "ix_pods_tenant_id_team_id_name",
                table: "pods");

            migrationBuilder.DropColumn(
                name: "team_type",
                table: "teams");

            migrationBuilder.CreateTable(
                name: "team_weekly_off",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    choice = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    day_of_week = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_team_weekly_off", x => new { x.tenant_id, x.team_id, x.from_month });
                    table.CheckConstraint("ck_team_weekly_off_choice", "choice in ('CompanyDefault', 'Day', 'None')");
                    table.CheckConstraint("ck_team_weekly_off_day_by_choice", "(choice = 'Day') = (day_of_week is not null)");
                    table.CheckConstraint("ck_team_weekly_off_day_of_week", "day_of_week between 0 and 6");
                    table.CheckConstraint("ck_team_weekly_off_from_month", "extract(day from from_month) = 1");
                    table.ForeignKey(
                        name: "fk_team_weekly_off_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_weekly_off_teams_tenant_id_team_id",
                        columns: x => new { x.tenant_id, x.team_id },
                        principalTable: "teams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_weekly_off_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_team_weekly_off_tenant_id_created_by",
                table: "team_weekly_off",
                columns: new[] { "tenant_id", "created_by" });

            // REQ-SETUP-002 AC-2: names are unique ignoring capitals among live rows; a removed name can be reused.
            migrationBuilder.Sql("""
                create unique index ux_teams_tenant_id_lower_name
                  on teams (tenant_id, lower(name)) where deleted_at is null;
                create unique index ux_pods_tenant_id_team_id_lower_name
                  on pods (tenant_id, team_id, lower(name)) where deleted_at is null;
                """);

            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("team_weekly_off", "select, insert, update"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                drop index ux_pods_tenant_id_team_id_lower_name;
                drop index ux_teams_tenant_id_lower_name;
                """);

            migrationBuilder.DropTable(
                name: "team_weekly_off");

            migrationBuilder.AddColumn<string>(
                name: "team_type",
                table: "teams",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Rentals");

            migrationBuilder.CreateIndex(
                name: "ix_teams_tenant_id_name",
                table: "teams",
                columns: new[] { "tenant_id", "name" },
                unique: true,
                filter: "deleted_at is null");

            migrationBuilder.AddCheckConstraint(
                name: "ck_teams_team_type",
                table: "teams",
                sql: "team_type in ('Rentals', 'Isd', 'P2', 'Service')");

            migrationBuilder.CreateIndex(
                name: "ix_pods_tenant_id_team_id_name",
                table: "pods",
                columns: new[] { "tenant_id", "team_id", "name" },
                unique: true,
                filter: "deleted_at is null");
        }
    }
}
