namespace App.Api.Tests.Database;

/// <summary>
/// Every company-owned table, with an insert of a new row for the company in @tenant. A new table must be added
/// here; <see cref="RowLevelSecurityCoverageTests"/> fails until it is.
/// </summary>
public static class CompanyOwnedTables
{
    public static readonly IReadOnlyDictionary<string, string> InsertNewRow = new Dictionary<string, string>
    {
        ["teams"] = "insert into teams (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'ISD')",
        ["pods"] = "insert into pods (tenant_id, id, team_id, name) values (@tenant, gen_random_uuid(), @team, 'Pod Z')",
        ["members"] = "insert into members (tenant_id, id, name, email, joined_date) values (@tenant, gen_random_uuid(), 'Priya', gen_random_uuid() || '@example.com', date '2026-06-01')",
        ["roster"] = """
            insert into roster (tenant_id, id, member_id, team_id, pod_id, fixed_pay, from_month)
              values (@tenant, gen_random_uuid(), @member, @team, @pod, 1, date '2030-01-01')
            """,
        ["designations"] = "insert into designations (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'Sales Executive')",
        ["roles"] = "insert into roles (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'Managers')",
        ["role_permissions"] = """
            insert into role_permissions (tenant_id, role_id, permission_code, scope)
              values (@tenant, @role, 'members.manage', 'Company')
            """,
        ["role_members"] = """
            insert into role_members (tenant_id, role_id, member_id)
              values (@tenant, @role, @member)
            """,
        ["invitations"] = """
            insert into invitations (tenant_id, id, member_id, email, token_hash, status, expires_at)
              values (@tenant, gen_random_uuid(), @member, 'new@example.com', @token_hash, 'Pending', now())
            """,
        ["company_settings"] = "insert into company_settings (tenant_id, name, time_zone, financial_year_start_month) values (@tenant, 'X', 'UTC', 1)",
        ["company_weekly_off"] = "insert into company_weekly_off (tenant_id, from_month, day_of_week) values (@tenant, date '2031-01-01', 0)",
        ["team_weekly_off"] = "insert into team_weekly_off (tenant_id, team_id, from_month, choice, day_of_week) values (@tenant, @team, date '2031-01-01', 'Day', 0)",
        ["member_weekly_off"] = "insert into member_weekly_off (tenant_id, member_id, from_month, choice, day_of_week) values (@tenant, @member, date '2031-01-01', 'Day', 0)",
        ["team_target_settings"] = """
            insert into team_target_settings (tenant_id, team_id, from_month, target_multiple, building_from, excellent_from)
              values (@tenant, @team, date '2031-01-01', 8, 6, 12)
            """,
        ["target_overrides"] = """
            insert into target_overrides (tenant_id, id, team_id, pod_id, month, amount)
              values (@tenant, gen_random_uuid(), @team, @pod, date '2031-01-01', 1)
            """,
        ["deals"] = """
            insert into deals (tenant_id, id, team_id, pod_id, closed_by_member_id, deal_date, property, type, gross, share_percent, net)
              values (@tenant, gen_random_uuid(), @team, @pod, @member, date '2031-01-05', 'Flat 1', 'Intake', 1000, 50, 500)
            """,
        ["audit_log"] = "insert into audit_log (tenant_id, id, action, entity_type) values (@tenant, gen_random_uuid(), 'test', 'test')",
    };

    /// <summary>
    /// Tables with tenant_id that are not company-owned, with the reason. They have no company policy by design.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> PlatformTablesWithTenantId = new Dictionary<string, string>
    {
        ["logins"] = "REQ-PLAT-003: the sign-in directory is read before the company is known",
        ["invitation_links"] = "REQ-SETUP-005: the sign-in directory's invitation links are opened before anyone signs in",
    };

    public static TheoryData<string> Names()
    {
        var data = new TheoryData<string>();
        foreach (var table in InsertNewRow.Keys)
        {
            data.Add(table);
        }

        return data;
    }
}