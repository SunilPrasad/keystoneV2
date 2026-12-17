using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// REQ-SETUP-008: designations replace positions. The fixed position and every rule on it go (the data is test
    /// data, so nothing is moved); each person may have one designation from the company's own list.
    /// </summary>
    public partial class Designations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // AC-6: a pod can have any mix of people, and only someone in a pod counts toward Pod Pay.
            migrationBuilder.Sql("""
                alter table roster drop constraint ex_roster_one_manager_per_pod;
                update roster set in_pod_pay = false where pod_id is null and in_pod_pay;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_roster_pod_by_position",
                table: "roster");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roster_position",
                table: "roster");

            migrationBuilder.DropColumn(
                name: "position",
                table: "roster");

            migrationBuilder.AddColumn<Guid>(
                name: "designation_id",
                table: "members",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "designations",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_designations", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_designations_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_designations_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_designations_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "area", "is_admin_only", "is_company_only", "name", "sort_order" },
                values: new object[] { "designations.manage", "Company", true, true, "Manage designations", 91 });

            migrationBuilder.AddCheckConstraint(
                name: "ck_roster_in_pod_pay_needs_pod",
                table: "roster",
                sql: "not in_pod_pay or pod_id is not null");

            migrationBuilder.CreateIndex(
                name: "ix_members_tenant_id_designation_id",
                table: "members",
                columns: new[] { "tenant_id", "designation_id" });

            migrationBuilder.CreateIndex(
                name: "ix_designations_tenant_id_created_by",
                table: "designations",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_designations_tenant_id_deleted_by",
                table: "designations",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.AddForeignKey(
                name: "fk_members_designations_tenant_id_designation_id",
                table: "members",
                columns: new[] { "tenant_id", "designation_id" },
                principalTable: "designations",
                principalColumns: new[] { "tenant_id", "id" },
                onDelete: ReferentialAction.Restrict);

            // AC-2: names are unique in the company ignoring capitals. Deleted designations don't count.
            migrationBuilder.Sql("""
                create unique index ux_designations_tenant_id_lower_name
                  on designations (tenant_id, lower(name)) where deleted_at is null;
                """);

            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("designations", "select, insert, update"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_members_designations_tenant_id_designation_id",
                table: "members");

            migrationBuilder.DropTable(
                name: "designations");

            migrationBuilder.DropCheckConstraint(
                name: "ck_roster_in_pod_pay_needs_pod",
                table: "roster");

            migrationBuilder.DropIndex(
                name: "ix_members_tenant_id_designation_id",
                table: "members");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "designations.manage");

            migrationBuilder.DropColumn(
                name: "designation_id",
                table: "members");

            migrationBuilder.AddColumn<string>(
                name: "position",
                table: "roster",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roster_pod_by_position",
                table: "roster",
                sql: "(position = 'SeniorManager') = (pod_id is null)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_roster_position",
                table: "roster",
                sql: "position in ('SeniorManager', 'Manager', 'SalesExecutive', 'SalesCoordinator')");

            migrationBuilder.Sql("""
                alter table roster add constraint ex_roster_one_manager_per_pod
                  exclude using gist (
                    tenant_id with =, pod_id with =,
                    daterange(from_month, until_month, '[]') with &&)
                  where (position = 'Manager' and deleted_at is null);
                """);
        }
    }
}
