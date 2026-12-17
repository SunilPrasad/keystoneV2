using App.Api.Tests.Database;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;
using App.Infrastructure.Provisioning;
using App.Infrastructure.Tenancy;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace App.Api.Tests.Api;

/// <summary>A company created the way the operator's setup command does it, plus helpers to add members.</summary>
public sealed record TestCompany(Guid TenantId, Guid AdminMemberId, string AdminEmail)
{
    public const string Password = "correct-horse-battery";

    public static async Task<TestCompany> CreateAsync(DatabaseFixture database, DateTimeOffset now, string? name = null)
    {
        var tenantId = Guid.NewGuid();
        var email = $"admin.{tenantId:N}@example.com";
        await using var context = SuperuserContext(database, tenantId);
        var created = await CompanyProvisioner.CreateAsync(
            context, tenantId, new NewCompany(name ?? $"Company {tenantId:N}", "Asha Admin", email, Hash(Password)), now);
        return new TestCompany(created.TenantId, created.AdminMemberId, email);
    }

    /// <summary>
    /// Adds a member with a login, given the named role from <see cref="TestRoles"/> (or none); the role is created the
    /// first time it is used. Returns their email.
    /// </summary>
    public async Task<string> AddMemberAsync(DatabaseFixture database, string? roleName)
    {
        var memberId = Guid.NewGuid();
        var email = $"member.{memberId:N}@example.com";
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await Sql.ExecuteAsync(
            connection,
            """
            insert into members (tenant_id, id, name, email, joined_date) values (@tenant, @member, 'Sam Member', @email, date '2026-04-01');
            insert into logins (email, normalized_email, password_hash, failed_count, tenant_id, member_id)
              values (@email, lower(@email), @hash, 0, @tenant, @member);
            """,
            ("tenant", TenantId),
            ("member", memberId),
            ("email", email),
            ("hash", Hash(Password)));
        await connection.CloseAsync();
        if (roleName is not null)
        {
            await GiveRoleAsync(database, memberId, roleName);
        }

        return email;
    }

    /// <summary>Gives a member the named role from <see cref="TestRoles"/>, creating the role the first time.</summary>
    public async Task GiveRoleAsync(DatabaseFixture database, Guid memberId, string roleName)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var grants = TestRoles.Grants[roleName];
        await Sql.ExecuteAsync(
            connection,
            """
            insert into roles (tenant_id, id, name)
              select @tenant, gen_random_uuid(), @role
              where not exists (select 1 from roles where tenant_id = @tenant and name = @role and deleted_at is null);
            insert into role_permissions (tenant_id, role_id, permission_code, scope)
              select @tenant, role.id, grant_row.code, grant_row.scope
              from roles role cross join unnest(@codes, @scopes) as grant_row(code, scope)
              where role.tenant_id = @tenant and role.name = @role and role.deleted_at is null
              on conflict do nothing;
            insert into role_members (tenant_id, role_id, member_id)
              select @tenant, id, @member from roles where tenant_id = @tenant and name = @role and deleted_at is null;
            """,
            ("tenant", TenantId),
            ("member", memberId),
            ("role", roleName),
            ("codes", grants.Select(grant => grant.Code).ToArray()),
            ("scopes", grants.Select(grant => grant.Scope).ToArray()));
    }

    public static string Hash(string password) =>
        new PasswordHasher<Login>().HashPassword(new Login { Email = "", NormalizedEmail = "", PasswordHash = "" }, password);

    public static KeystoneDbContext SuperuserContext(DatabaseFixture database, Guid tenantId)
    {
        var options = new DbContextOptionsBuilder<KeystoneDbContext>();
        DatabaseRegistration.Configure(options, database.SuperuserConnectionString);
        return new KeystoneDbContext(options.Options, new FixedTenantContext(tenantId), TimeProvider.System);
    }
}