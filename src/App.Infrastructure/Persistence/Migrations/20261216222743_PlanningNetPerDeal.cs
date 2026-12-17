using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanningNetPerDeal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "planning_net_per_deal",
                table: "team_target_settings",
                type: "numeric(14,2)",
                precision: 14,
                scale: 2,
                nullable: false,
                defaultValue: 20000m);

            migrationBuilder.AddCheckConstraint(
                name: "ck_team_target_settings_planning_net",
                table: "team_target_settings",
                sql: "planning_net_per_deal > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_team_target_settings_planning_net",
                table: "team_target_settings");

            migrationBuilder.DropColumn(
                name: "planning_net_per_deal",
                table: "team_target_settings");
        }
    }
}
