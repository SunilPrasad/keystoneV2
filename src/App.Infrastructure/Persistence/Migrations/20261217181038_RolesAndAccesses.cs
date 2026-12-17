using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RolesAndAccesses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "can_close_deals",
                table: "roster");

            migrationBuilder.AddColumn<string>(
                name: "area",
                table: "permissions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "is_admin_only",
                table: "permissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_company_only",
                table: "permissions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "sort_order",
                table: "permissions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_admin = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_roles_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roles_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roles_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_members",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_members", x => new { x.tenant_id, x.role_id, x.member_id });
                    table.ForeignKey(
                        name: "fk_role_members_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_members_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_members_roles_tenant_id_role_id",
                        columns: x => new { x.tenant_id, x.role_id },
                        principalTable: "roles",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_members_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "role_permissions",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_permissions", x => new { x.tenant_id, x.role_id, x.permission_code });
                    table.CheckConstraint("ck_role_permissions_scope", "scope in ('Own', 'Pod', 'Team', 'Company')");
                    table.ForeignKey(
                        name: "fk_role_permissions_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permissions_permissions_permission_code",
                        column: x => x.permission_code,
                        principalTable: "permissions",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permissions_roles_tenant_id_role_id",
                        columns: x => new { x.tenant_id, x.role_id },
                        principalTable: "roles",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_role_permissions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_role_members_tenant_id_created_by",
                table: "role_members",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_role_members_tenant_id_member_id",
                table: "role_members",
                columns: new[] { "tenant_id", "member_id" });

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_permission_code",
                table: "role_permissions",
                column: "permission_code");

            migrationBuilder.CreateIndex(
                name: "ix_role_permissions_tenant_id_created_by",
                table: "role_permissions",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_roles_tenant_id_created_by",
                table: "roles",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_roles_tenant_id_deleted_by",
                table: "roles",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ux_roles_one_admin_role",
                table: "roles",
                column: "tenant_id",
                unique: true,
                filter: "is_admin");

            migrationBuilder.CreateIndex(
                name: "ux_roles_tenant_id_name",
                table: "roles",
                columns: new[] { "tenant_id", "name" },
                unique: true,
                filter: "deleted_at is null");
        
            // REQ-SETUP-004: security groups become roles. Each company keeps its Admin role and the people in it; the
            // ready-made groups are not carried over (a company creates its own roles, AC-2). The old tables force row
            // level security with a policy for app_user only, so the owner reads them for the copy with it switched off.
            migrationBuilder.Sql("""
                alter table security_groups no force row level security;
                alter table security_group_members no force row level security;

                insert into roles (tenant_id, id, name, is_admin, created_at, created_by)
                  select tenant_id, id, name, true, created_at, created_by
                  from security_groups
                  where is_system and deleted_at is null;

                insert into role_members (tenant_id, role_id, member_id, created_at, created_by)
                  select link.tenant_id, link.security_group_id, link.member_id, link.created_at, link.created_by
                  from security_group_members link
                  join security_groups admin_group
                    on admin_group.tenant_id = link.tenant_id and admin_group.id = link.security_group_id
                  where admin_group.is_system and admin_group.deleted_at is null;
                """);

            // One tenant-isolation policy per company-owned table. Roles are deleted softly (update); link rows outright.
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("roles", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("role_permissions", "select, insert, update, delete"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("role_members", "select, insert, update, delete"));

            migrationBuilder.DropTable(
                name: "security_group_members");

            migrationBuilder.DropTable(
                name: "security_group_permissions");

            migrationBuilder.DropTable(
                name: "security_groups");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "security_groups.manage");

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "audit_log.view",
                columns: new[] { "area", "is_company_only", "name", "sort_order" },
                values: new object[] { "Company", true, "View change log", 53 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "invitations.manage",
                columns: new[] { "area", "is_company_only", "name", "sort_order" },
                values: new object[] { "Company", true, "Manage logins", 51 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "members.manage",
                columns: new[] { "area", "name", "sort_order" },
                values: new object[] { "People", "Manage members", 31 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "members.view",
                columns: new[] { "area", "sort_order" },
                values: new object[] { "People", 30 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "organisation.manage",
                columns: new[] { "area", "is_company_only", "sort_order" },
                values: new object[] { "Company", true, 50 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "salaries.view",
                columns: new[] { "area", "name", "sort_order" },
                values: new object[] { "People", "View salaries", 32 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "settings.manage",
                columns: new[] { "area", "is_company_only", "name", "sort_order" },
                values: new object[] { "Company", true, "Company settings", 52 });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "targets.set",
                columns: new[] { "area", "sort_order" },
                values: new object[] { "Plan", 41 });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "area", "name", "sort_order" },
                values: new object[,]
                {
                    { "deals.close", "Deals", "Close deals (log a deal)", 21 },
                    { "deals.edit", "Deals", "Edit and delete deals", 22 },
                    { "deals.view", "Deals", "View deals", 20 },
                    { "home.view", "Home", "View Home", 10 }
                });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "area", "is_admin_only", "is_company_only", "is_sensitive", "name", "sort_order" },
                values: new object[] { "roles.manage", "Company", true, true, true, "Manage roles", 90 });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "area", "name", "sort_order" },
                values: new object[] { "targets.view", "Plan", "View targets", 40 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "role_members");

            migrationBuilder.DropTable(
                name: "role_permissions");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "deals.close");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "deals.edit");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "deals.view");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "home.view");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "roles.manage");

            migrationBuilder.DeleteData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "targets.view");

            migrationBuilder.DropColumn(
                name: "area",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "is_admin_only",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "is_company_only",
                table: "permissions");

            migrationBuilder.DropColumn(
                name: "sort_order",
                table: "permissions");

            migrationBuilder.AddColumn<bool>(
                name: "can_close_deals",
                table: "roster",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "security_groups",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_security_groups", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_security_groups_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_groups_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_groups_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "security_group_members",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    security_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_security_group_members", x => new { x.tenant_id, x.security_group_id, x.member_id });
                    table.ForeignKey(
                        name: "fk_security_group_members_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_members_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_members_security_groups_tenant_id_security_g",
                        columns: x => new { x.tenant_id, x.security_group_id },
                        principalTable: "security_groups",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_members_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "security_group_permissions",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    security_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permission_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_security_group_permissions", x => new { x.tenant_id, x.security_group_id, x.permission_code });
                    table.CheckConstraint("ck_security_group_permissions_scope", "scope in ('Own', 'Pod', 'Team', 'Company')");
                    table.ForeignKey(
                        name: "fk_security_group_permissions_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_permissions_permissions_permission_code",
                        column: x => x.permission_code,
                        principalTable: "permissions",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_permissions_security_groups_tenant_id_securi",
                        columns: x => new { x.tenant_id, x.security_group_id },
                        principalTable: "security_groups",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_security_group_permissions_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "audit_log.view",
                column: "name",
                value: "View the audit log");

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "invitations.manage",
                column: "name",
                value: "Send and cancel invitations");

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "members.manage",
                column: "name",
                value: "Add, edit and remove members");

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "salaries.view",
                column: "name",
                value: "View fixed pay");

            migrationBuilder.UpdateData(
                table: "permissions",
                keyColumn: "code",
                keyValue: "settings.manage",
                column: "name",
                value: "Change company settings");

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "is_sensitive", "name" },
                values: new object[] { "security_groups.manage", true, "Manage security groups and who is in them" });

            migrationBuilder.CreateIndex(
                name: "ix_security_group_members_tenant_id_created_by",
                table: "security_group_members",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_security_group_members_tenant_id_member_id",
                table: "security_group_members",
                columns: new[] { "tenant_id", "member_id" });

            migrationBuilder.CreateIndex(
                name: "ix_security_group_permissions_permission_code",
                table: "security_group_permissions",
                column: "permission_code");

            migrationBuilder.CreateIndex(
                name: "ix_security_group_permissions_tenant_id_created_by",
                table: "security_group_permissions",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_security_groups_tenant_id_created_by",
                table: "security_groups",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_security_groups_tenant_id_deleted_by",
                table: "security_groups",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_security_groups_tenant_id_name",
                table: "security_groups",
                columns: new[] { "tenant_id", "name" },
                unique: true,
                filter: "deleted_at is null");

            migrationBuilder.CreateIndex(
                name: "ux_security_groups_one_admin_group",
                table: "security_groups",
                column: "tenant_id",
                unique: true,
                filter: "is_system");

            // Back to security groups: the tables come back empty, with their policies; the roles' rows are not copied.
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("security_groups", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("security_group_permissions", "select, insert, update, delete"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("security_group_members", "select, insert, update, delete"));
        }
    }
}
