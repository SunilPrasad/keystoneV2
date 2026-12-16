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

    /// <summary>Adds a member with a login, in the named ready-made group (or none). Returns their email.</summary>
    public async Task<string> AddMemberAsync(DatabaseFixture database, string? groupName)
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
            insert into security_group_members (tenant_id, security_group_id, member_id)
              select @tenant, id, @member from security_groups where tenant_id = @tenant and name = @group;
            """,
            ("tenant", TenantId),
            ("member", memberId),
            ("email", email),
            ("hash", Hash(Password)),
            ("group", groupName ?? "no group"));
        return email;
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