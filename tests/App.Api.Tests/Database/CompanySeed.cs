using System.Security.Cryptography;

namespace App.Api.Tests.Database;

/// <summary>One company with a row in every company-owned table, written as superuser (RLS bypassed).</summary>
public sealed record CompanySeed(
    Guid TenantId,
    Guid TeamId,
    Guid PodId,
    Guid MemberId,
    string Email,
    Guid LoginId,
    Guid RosterLineId,
    Guid AdminRoleId,
    Guid InvitationId,
    Guid AuditEntryId)
{
    public static async Task<CompanySeed> CreateAsync(DatabaseFixture database)
    {
        var tenantId = Guid.NewGuid();
        var seed = new CompanySeed(
            tenantId, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), $"rahul.{tenantId:N}@example.com", Guid.NewGuid(),
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var email = seed.Email;

        await using var connection = await database.OpenSuperuserConnectionAsync();
        await Sql.ExecuteAsync(
            connection,
            """
            insert into tenants (id, name, status) values (@tenant, 'Company ' || @tenant::text, 'Active');
            insert into teams (tenant_id, id, name) values (@tenant, @team, 'Rentals');
            insert into pods (tenant_id, id, team_id, name) values (@tenant, @pod, @team, 'Pod A');
            insert into members (tenant_id, id, name, email, joined_date)
              values (@tenant, @member, 'Rahul', @email, date '2026-04-01');
            insert into logins (id, email, normalized_email, password_hash, failed_count, tenant_id, member_id)
              values (@login, @email, lower(@email), 'not-a-real-hash', 0, @tenant, @member);
            insert into company_settings (tenant_id, name, time_zone, financial_year_start_month)
              values (@tenant, 'Company ' || @tenant::text, 'Asia/Kolkata', 4);
            insert into company_weekly_off (tenant_id, from_month, day_of_week) values (@tenant, date '2026-04-01', 2);
            insert into member_weekly_off (tenant_id, member_id, from_month, choice, day_of_week) values (@tenant, @member, date '2026-04-01', 'Day', 0);
            insert into team_weekly_off (tenant_id, team_id, from_month, choice, day_of_week) values (@tenant, @team, date '2026-04-01', 'Day', 0);
            insert into roster (tenant_id, id, member_id, team_id, pod_id, fixed_pay, in_pod_pay, from_month)
              values (@tenant, @line, @member, @team, @pod, 45000, true, date '2026-04-01');
            insert into roles (tenant_id, id, name, is_admin) values (@tenant, @role, 'Admin', true);
            insert into designations (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'Sales Executive');
            insert into role_permissions (tenant_id, role_id, permission_code, scope)
              values (@tenant, @role, 'members.view', 'Company');
            insert into role_members (tenant_id, role_id, member_id)
              values (@tenant, @role, @member);
            insert into invitations (tenant_id, id, member_id, email, token_hash, status, expires_at)
              values (@tenant, @invitation, @member, @email, @token_hash, 'Pending', now() + interval '7 days');
            insert into team_target_settings (tenant_id, team_id, from_month, target_multiple, building_from, excellent_from)
              values (@tenant, @team, date '2026-04-01', 7, 5, 10);
            insert into target_overrides (tenant_id, id, team_id, pod_id, month, amount)
              values (@tenant, gen_random_uuid(), @team, @pod, date '2026-04-01', 350000);
            insert into deals (tenant_id, id, team_id, pod_id, closed_by_member_id, deal_date, property, type, gross, share_percent, net)
              values (@tenant, gen_random_uuid(), @team, @pod, @member, date '2026-04-10', 'Flat 1', 'Intake', 50000, 50, 25000);
            insert into audit_log (tenant_id, id, action, entity_type, entity_id)
              values (@tenant, @audit, 'member.added', 'member', @member);
            """,
            ("tenant", seed.TenantId),
            ("team", seed.TeamId),
            ("pod", seed.PodId),
            ("login", seed.LoginId),
            ("member", seed.MemberId),
            ("line", seed.RosterLineId),
            ("role", seed.AdminRoleId),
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
        ("role", AdminRoleId),
        ("token_hash", RandomTokenHash()),
    ];
}