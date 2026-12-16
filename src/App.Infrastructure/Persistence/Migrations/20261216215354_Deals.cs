using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Deals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "deals",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pod_id = table.Column<Guid>(type: "uuid", nullable: false),
                    closed_by_member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coordinator_member_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deal_date = table.Column<DateOnly>(type: "date", nullable: false),
                    property = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    renter = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    gross = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    share_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    net = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deals", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_deals_gross", "gross >= 0");
                    table.CheckConstraint("ck_deals_net", "net >= 0");
                    table.CheckConstraint("ck_deals_service", "type <> 'Service' or gross = 0");
                    table.CheckConstraint("ck_deals_share", "share_percent between 0 and 100");
                    table.CheckConstraint("ck_deals_type", "type in ('DirectPortfolio', 'DirectOpenMarket', 'Intake', 'Release', 'Service')");
                    table.ForeignKey(
                        name: "fk_deals_members_tenant_id_closed_by_member_id",
                        columns: x => new { x.tenant_id, x.closed_by_member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deals_members_tenant_id_coordinator_member_id",
                        columns: x => new { x.tenant_id, x.coordinator_member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deals_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deals_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deals_pods_tenant_id_team_id_pod_id",
                        columns: x => new { x.tenant_id, x.team_id, x.pod_id },
                        principalTable: "pods",
                        principalColumns: new[] { "tenant_id", "team_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deals_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_closed_by_member_id",
                table: "deals",
                columns: new[] { "tenant_id", "closed_by_member_id" });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_coordinator_member_id",
                table: "deals",
                columns: new[] { "tenant_id", "coordinator_member_id" });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_created_by",
                table: "deals",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_deleted_by",
                table: "deals",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_team_id_deal_date",
                table: "deals",
                columns: new[] { "tenant_id", "team_id", "deal_date" });

            migrationBuilder.CreateIndex(
                name: "ix_deals_tenant_id_team_id_pod_id",
                table: "deals",
                columns: new[] { "tenant_id", "team_id", "pod_id" });

            // Deals are removed softly, so the app never deletes a row.
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("deals", "select, insert, update"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "deals");
        }
    }
}
