using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembersAndRoster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "can_close_deals",
                table: "roster",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "in_pod_pay",
                table: "roster",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "members",
                type: "character varying(320)",
                maxLength: 320,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(320)",
                oldMaxLength: 320,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "member_weekly_off",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    choice = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    day_of_week = table.Column<short>(type: "smallint", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_member_weekly_off", x => new { x.tenant_id, x.member_id, x.from_month });
                    table.CheckConstraint("ck_member_weekly_off_choice", "choice in ('TeamDefault', 'Day', 'None')");
                    table.CheckConstraint("ck_member_weekly_off_day_by_choice", "(choice = 'Day') = (day_of_week is not null)");
                    table.CheckConstraint("ck_member_weekly_off_day_of_week", "day_of_week between 0 and 6");
                    table.CheckConstraint("ck_member_weekly_off_from_month", "extract(day from from_month) = 1");
                    table.ForeignKey(
                        name: "fk_member_weekly_off_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_member_weekly_off_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_member_weekly_off_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_members_joined_date_first_of_month",
                table: "members",
                sql: "extract(day from joined_date) = 1");

            migrationBuilder.AddCheckConstraint(
                name: "ck_members_left_date_last_of_month",
                table: "members",
                sql: "left_date is null or extract(day from left_date + 1) = 1");

            migrationBuilder.CreateIndex(
                name: "ix_member_weekly_off_tenant_id_created_by",
                table: "member_weekly_off",
                columns: new[] { "tenant_id", "created_by" });

            // Existing lines get the ticks their position pre-fills (on for the ASM and SEs).
            migrationBuilder.Sql("""
                update roster set in_pod_pay = true, can_close_deals = true
                where position in ('Manager', 'SalesExecutive');
                """);

            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("member_weekly_off", "select, insert, update"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "member_weekly_off");

            migrationBuilder.DropCheckConstraint(
                name: "ck_members_joined_date_first_of_month",
                table: "members");

            migrationBuilder.DropCheckConstraint(
                name: "ck_members_left_date_last_of_month",
                table: "members");

            migrationBuilder.DropColumn(
                name: "can_close_deals",
                table: "roster");

            migrationBuilder.DropColumn(
                name: "in_pod_pay",
                table: "roster");

            migrationBuilder.AlterColumn<string>(
                name: "email",
                table: "members",
                type: "character varying(320)",
                maxLength: 320,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(320)",
                oldMaxLength: 320);
        }
    }
}
