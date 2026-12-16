using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PodTargets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "target_overrides",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pod_id = table.Column<Guid>(type: "uuid", nullable: true),
                    month = table.Column<DateOnly>(type: "date", nullable: false),
                    amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_target_overrides", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_target_overrides_amount", "amount >= 0");
                    table.CheckConstraint("ck_target_overrides_month", "extract(day from month) = 1");
                    table.ForeignKey(
                        name: "fk_target_overrides_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_target_overrides_pods_tenant_id_pod_id",
                        columns: x => new { x.tenant_id, x.pod_id },
                        principalTable: "pods",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_target_overrides_teams_tenant_id_team_id",
                        columns: x => new { x.tenant_id, x.team_id },
                        principalTable: "teams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_target_overrides_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "team_target_settings",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    target_multiple = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    building_from = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    excellent_from = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_team_target_settings", x => new { x.tenant_id, x.team_id, x.from_month });
                    table.CheckConstraint("ck_team_target_settings_from_month", "extract(day from from_month) = 1");
                    table.CheckConstraint("ck_team_target_settings_rising", "building_from > 0 and building_from < target_multiple and target_multiple < excellent_from");
                    table.ForeignKey(
                        name: "fk_team_target_settings_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_target_settings_teams_tenant_id_team_id",
                        columns: x => new { x.tenant_id, x.team_id },
                        principalTable: "teams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_team_target_settings_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "name" },
                values: new object[] { "targets.set", "Set targets" });

            migrationBuilder.CreateIndex(
                name: "ix_target_overrides_tenant_id_created_by",
                table: "target_overrides",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ux_target_overrides_pod_month",
                table: "target_overrides",
                columns: new[] { "tenant_id", "pod_id", "month" },
                unique: true,
                filter: "pod_id is not null");

            migrationBuilder.CreateIndex(
                name: "ux_target_overrides_team_month",
                table: "target_overrides",
                columns: new[] { "tenant_id", "team_id", "month" },
                unique: true,
                filter: "pod_id is null");

            migrationBuilder.CreateIndex(
                name: "ix_team_target_settings_tenant_id_created_by",
                table: "team_target_settings",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("team_target_settings", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("target_overrides", "select, insert, update, delete"));

            // Existing companies get the new permission as a new company would: the Admin group (which holds every
            // permission) at Company scope, and the ready-made Senior Manager group at Team scope.
            migrationBuilder.Sql("""
                insert into security_group_permissions (tenant_id, security_group_id, permission_code, scope)
                select tenant_id, id, 'targets.set', 'Company' from security_groups where is_system
                on conflict do nothing;
                insert into security_group_permissions (tenant_id, security_group_id, permission_code, scope)
                select tenant_id, id, 'targets.set', 'Team' from security_groups
                where not is_system and name = 'Senior Manager' and deleted_at is null
                on conflict do nothing;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "target_overrides");

            migrationBuilder.DropTable(
                name: "team_target_settings");

            migrationBuilder.Sql("delete from security_group_permissions where permission_code = 'targets.set';");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "targets.set");
        }
    }
}
