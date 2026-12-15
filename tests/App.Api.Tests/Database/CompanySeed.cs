using System.Security.Cryptography;

using Npgsql;

namespace App.Api.Tests.Database;

/// <summary>One company with a row in every company-owned table, written as superuser (RLS bypassed).</summary>
public sealed record CompanySeed(
    Guid TenantId,
    Guid TeamId,
    Guid PodId,
    Guid MemberId,
    string Auth0Id,
    Guid RosterLineId,
    Guid AdminGroupId,
    Guid InvitationId,
    Guid AuditEntryId)
{
    public static async Task<CompanySeed> CreateAsync(DatabaseFixture database)
    {
        var seed = new CompanySeed(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), $"test|{Guid.NewGuid():N}",
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var email = $"rahul.{seed.TenantId:N}@example.com";

        await using var connection = await database.OpenSuperuserConnectionAsync();
        await Sql.ExecuteAsync(
            connection,
            """
            insert into tenants (id, name, status, time_zone, financial_year_start_month)
              values (@tenant, 'Company ' || @tenant::text, 'Active', 'Asia/Kolkata', 4);
            insert into teams (tenant_id, id, name, team_type) values (@tenant, @team, 'Rentals', 'Rentals');
            insert into pods (tenant_id, id, team_id, name) values (@tenant, @pod, @team, 'Pod A');
            insert into members (tenant_id, id, name, email, auth0_id, joined_date)
              values (@tenant, @member, 'Rahul', @email, @auth0_id, date '2026-04-01');
            insert into roster (tenant_id, id, member_id, team_id, pod_id, position, fixed_pay, from_month)
              values (@tenant, @line, @member, @team, @pod, 'Manager', 45000, date '2026-04-01');
            insert into security_groups (tenant_id, id, name, is_system) values (@tenant, @group, 'Admin', true);
            insert into security_group_permissions (tenant_id, security_group_id, permission_code, scope)
              values (@tenant, @group, 'members.view', 'Company');
            insert into security_group_members (tenant_id, security_group_id, member_id)
              values (@tenant, @group, @member);
            insert into invitations (tenant_id, id, member_id, email, token_hash, status, expires_at)
              values (@tenant, @invitation, @member, @email, @token_hash, 'Pending', now() + interval '7 days');
            insert into audit_log (tenant_id, id, action, entity_type, entity_id)
              values (@tenant, @audit, 'member.added', 'member', @member);
            """,
            ("tenant", seed.TenantId),
            ("team", seed.TeamId),
            ("pod", seed.PodId),
            ("auth0_id", seed.Auth0Id),
            ("member", seed.MemberId),
            ("line", seed.RosterLineId),
            ("group", seed.AdminGroupId),
            ("invitation", seed.InvitationId),
            ("audit", seed.AuditEntryId),
            ("email", email),
            ("token_hash", RandomTokenHash()));
        return seed;
    }

    public static string RandomTokenHash() => Convert.ToHexStringLower(SHA256.HashData(Guid.NewGuid().ToByteArray()));

    /// <summary>The parameters the insert templates in <see cref="CompanyOwnedTables"/> use.</summary>
    public (string Name, object Value)[] Parameters() =>
    [
        ("tenant", TenantId),
        ("team", TeamId),
        ("pod", PodId),
        ("member", MemberId),
        ("group", AdminGroupId),
        ("token_hash", RandomTokenHash()),
    ];
}