using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace App.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CreateFoundationTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:btree_gist", ",,");

            migrationBuilder.CreateTable(
                name: "permissions",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_sensitive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_permissions", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "tenants",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    financial_year_start_month = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tenants", x => x.id);
                    table.CheckConstraint("ck_tenants_financial_year_start_month", "financial_year_start_month between 1 and 12");
                    table.CheckConstraint("ck_tenants_status", "status in ('Active', 'Suspended')");
                });

            migrationBuilder.CreateTable(
                name: "members",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    auth0_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    joined_date = table.Column<DateOnly>(type: "date", nullable: false),
                    left_date = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_members", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_members_left_date", "left_date is null or left_date >= joined_date");
                    table.ForeignKey(
                        name: "fk_members_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_members_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_members_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entity_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entity_id = table.Column<Guid>(type: "uuid", nullable: true),
                    before = table.Column<string>(type: "jsonb", nullable: true),
                    after = table.Column<string>(type: "jsonb", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_audit_log_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_audit_log_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "invitations",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_invitations", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_invitations_status", "status in ('Pending', 'Accepted', 'Expired', 'Cancelled')");
                    table.ForeignKey(
                        name: "fk_invitations_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invitations_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_invitations_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "security_groups",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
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
                name: "teams",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    team_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    target_override = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_teams", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_teams_target_override", "target_override is null or target_override >= 0");
                    table.CheckConstraint("ck_teams_team_type", "team_type in ('Rentals', 'Isd', 'P2', 'Service')");
                    table.ForeignKey(
                        name: "fk_teams_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_teams_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_teams_tenants_tenant_id",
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
                    scope = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "pods",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pods", x => new { x.tenant_id, x.id });
                    table.UniqueConstraint("ak_pods_tenant_id_team_id_id", x => new { x.tenant_id, x.team_id, x.id });
                    table.ForeignKey(
                        name: "fk_pods_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pods_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pods_teams_tenant_id_team_id",
                        columns: x => new { x.tenant_id, x.team_id },
                        principalTable: "teams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_pods_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "roster",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    member_id = table.Column<Guid>(type: "uuid", nullable: false),
                    team_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pod_id = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fixed_pay = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    from_month = table.Column<DateOnly>(type: "date", nullable: false),
                    until_month = table.Column<DateOnly>(type: "date", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roster", x => new { x.tenant_id, x.id });
                    table.CheckConstraint("ck_roster_fixed_pay", "fixed_pay >= 0");
                    table.CheckConstraint("ck_roster_from_month", "extract(day from from_month) = 1");
                    table.CheckConstraint("ck_roster_pod_by_position", "(position = 'SeniorManager') = (pod_id is null)");
                    table.CheckConstraint("ck_roster_position", "position in ('SeniorManager', 'Manager', 'SalesExecutive', 'SalesCoordinator')");
                    table.CheckConstraint("ck_roster_until_month", "until_month is null or (extract(day from until_month) = 1 and until_month >= from_month)");
                    table.ForeignKey(
                        name: "fk_roster_members_tenant_id_created_by",
                        columns: x => new { x.tenant_id, x.created_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roster_members_tenant_id_deleted_by",
                        columns: x => new { x.tenant_id, x.deleted_by },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roster_members_tenant_id_member_id",
                        columns: x => new { x.tenant_id, x.member_id },
                        principalTable: "members",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roster_pods_tenant_id_team_id_pod_id",
                        columns: x => new { x.tenant_id, x.team_id, x.pod_id },
                        principalTable: "pods",
                        principalColumns: new[] { "tenant_id", "team_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roster_teams_tenant_id_team_id",
                        columns: x => new { x.tenant_id, x.team_id },
                        principalTable: "teams",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_roster_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "permissions",
                columns: new[] { "code", "is_sensitive", "name" },
                values: new object[,]
                {
                    { "audit_log.view", false, "View the audit log" },
                    { "invitations.manage", false, "Send and cancel invitations" },
                    { "members.manage", false, "Add, edit and remove members" },
                    { "members.view", false, "View members" },
                    { "organisation.manage", false, "Manage teams and pods" },
                    { "salaries.view", true, "View fixed pay" },
                    { "security_groups.manage", true, "Manage security groups and who is in them" },
                    { "settings.manage", false, "Change company settings" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_tenant_id_created_at",
                table: "audit_log",
                columns: new[] { "tenant_id", "created_at" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_tenant_id_created_by",
                table: "audit_log",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_tenant_id_entity_type_entity_id",
                table: "audit_log",
                columns: new[] { "tenant_id", "entity_type", "entity_id" });

            migrationBuilder.CreateIndex(
                name: "ix_invitations_tenant_id_created_by",
                table: "invitations",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_invitations_tenant_id_member_id",
                table: "invitations",
                columns: new[] { "tenant_id", "member_id" });

            migrationBuilder.CreateIndex(
                name: "ix_invitations_token_hash",
                table: "invitations",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_members_tenant_id_auth0_id",
                table: "members",
                columns: new[] { "tenant_id", "auth0_id" },
                unique: true,
                filter: "auth0_id is not null and deleted_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_members_tenant_id_created_by",
                table: "members",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_members_tenant_id_deleted_by",
                table: "members",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_pods_tenant_id_created_by",
                table: "pods",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_pods_tenant_id_deleted_by",
                table: "pods",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_pods_tenant_id_team_id_name",
                table: "pods",
                columns: new[] { "tenant_id", "team_id", "name" },
                unique: true,
                filter: "deleted_at is null");

            migrationBuilder.CreateIndex(
                name: "ix_roster_tenant_id_created_by",
                table: "roster",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_roster_tenant_id_deleted_by",
                table: "roster",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_roster_tenant_id_member_id_from_month",
                table: "roster",
                columns: new[] { "tenant_id", "member_id", "from_month" });

            migrationBuilder.CreateIndex(
                name: "ix_roster_tenant_id_pod_id_from_month",
                table: "roster",
                columns: new[] { "tenant_id", "pod_id", "from_month" });

            migrationBuilder.CreateIndex(
                name: "ix_roster_tenant_id_team_id_pod_id",
                table: "roster",
                columns: new[] { "tenant_id", "team_id", "pod_id" });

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

            migrationBuilder.CreateIndex(
                name: "ix_teams_tenant_id_created_by",
                table: "teams",
                columns: new[] { "tenant_id", "created_by" });

            migrationBuilder.CreateIndex(
                name: "ix_teams_tenant_id_deleted_by",
                table: "teams",
                columns: new[] { "tenant_id", "deleted_by" });

            migrationBuilder.CreateIndex(
                name: "ix_teams_tenant_id_name",
                table: "teams",
                columns: new[] { "tenant_id", "name" },
                unique: true,
                filter: "deleted_at is null");

            // ---- Rules EF Core cannot express (REQ-PLAT-001) ----

            // AC-2.1: a member has one roster line in force per month. AC-2.2: one Manager per pod per month.
            // Ranges are inclusive months; an empty until_month means "onwards". Deleted lines do not count.
            migrationBuilder.Sql("""
                alter table roster add constraint ex_roster_one_line_per_month
                  exclude using gist (
                    tenant_id with =, member_id with =,
                    daterange(from_month, until_month, '[]') with &&)
                  where (deleted_at is null);

                alter table roster add constraint ex_roster_one_manager_per_pod
                  exclude using gist (
                    tenant_id with =, pod_id with =,
                    daterange(from_month, until_month, '[]') with &&)
                  where (position = 'Manager' and deleted_at is null);
                """);

            // AC-3.2 and AC-4.1: emails are unique ignoring capitals.
            migrationBuilder.Sql("""
                create unique index ux_members_tenant_id_lower_email
                  on members (tenant_id, lower(email))
                  where email is not null and deleted_at is null;

                create unique index ux_invitations_one_pending_per_email
                  on invitations (tenant_id, lower(email))
                  where status = 'Pending';
                """);

            // AC-1.1 to AC-1.3: one tenant-isolation policy per company-owned table. Business records are
            // deleted softly (update), so they get no delete grant; link rows are deleted outright.
            migrationBuilder.Sql($"grant usage on schema public to {RowLevelSecurity.AppRole};");
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("teams", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("pods", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("members", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("roster", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("security_groups", "select, insert, update"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation(
                "security_group_permissions", "select, insert, update, delete"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation(
                "security_group_members", "select, insert, update, delete"));
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("invitations", "select, insert, update"));

            // AC-4.2: the audit log is append-only for the application.
            migrationBuilder.Sql(RowLevelSecurity.TenantIsolation("audit_log", "select, insert"));

            // AC-4.3: shared tables. The application reads permissions and only its own company row.
            // Companies are created by the platform, not by the application.
            migrationBuilder.Sql($"""
                grant select on permissions to {RowLevelSecurity.AppRole};

                alter table tenants enable row level security;
                alter table tenants force row level security;
                grant select on tenants to {RowLevelSecurity.AppRole};
                create policy tenant_isolation on tenants for select to {RowLevelSecurity.AppRole}
                  using (id = {RowLevelSecurity.CurrentTenant});
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "invitations");

            migrationBuilder.DropTable(
                name: "roster");

            migrationBuilder.DropTable(
                name: "security_group_members");

            migrationBuilder.DropTable(
                name: "security_group_permissions");

            migrationBuilder.DropTable(
                name: "pods");

            migrationBuilder.DropTable(
                name: "permissions");

            migrationBuilder.DropTable(
                name: "security_groups");

            migrationBuilder.DropTable(
                name: "teams");

            migrationBuilder.DropTable(
                name: "members");

            migrationBuilder.DropTable(
                name: "tenants");
        }
    }
}
