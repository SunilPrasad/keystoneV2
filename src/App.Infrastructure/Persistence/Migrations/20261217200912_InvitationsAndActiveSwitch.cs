using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace App.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// REQ-SETUP-005 Invite and sign in: the Active switch on members, how long invitation links last, and the
    /// sign-in directory's invitation links (decided on #13).
    /// </summary>
    public partial class InvitationsAndActiveSwitch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "members",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "invitation_expiry_days",
                table: "company_settings",
                type: "integer",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.CreateTable(
                name: "invitation_links",
                columns: table => new
                {
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    invitation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    normalized_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invitation_links", x => x.token_hash);
                    table.ForeignKey(
                        name: "fk_invitation_links_invitations_tenant_id_invitation_id",
                        columns: x => new { x.tenant_id, x.invitation_id },
                        principalTable: "invitations",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_invitation_links_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_company_settings_invitation_expiry_days",
                table: "company_settings",
                sql: "invitation_expiry_days between 1 and 30");

            migrationBuilder.CreateIndex(
                name: "ix_invitation_links_normalized_email",
                table: "invitation_links",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "ix_invitation_links_tenant_id_invitation_id",
                table: "invitation_links",
                columns: new[] { "tenant_id", "invitation_id" });

            // A platform table like logins: no company policy, read only by the sign-in service, one hash at a time.
            // Links are deleted once used or replaced (AC-5), so the application may delete them.
            migrationBuilder.Sql($"grant select, insert, delete on invitation_links to {RowLevelSecurity.AppRole};");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "invitation_links");

            migrationBuilder.DropCheckConstraint(
                name: "ck_company_settings_invitation_expiry_days",
                table: "company_settings");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "members");

            migrationBuilder.DropColumn(
                name: "invitation_expiry_days",
                table: "company_settings");
        }
    }
}
