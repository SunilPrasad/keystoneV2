namespace App.Api.Tests.Database;

/// <summary>
/// Every company-owned table, with an insert of a new row for the company in @tenant. A new table must be added
/// here; <see cref="RowLevelSecurityCoverageTests"/> fails until it is.
/// </summary>
public static class CompanyOwnedTables
{
    public static readonly IReadOnlyDictionary<string, string> InsertNewRow = new Dictionary<string, string>
    {
        ["teams"] = "insert into teams (tenant_id, id, name, team_type) values (@tenant, gen_random_uuid(), 'ISD', 'Isd')",
        ["pods"] = "insert into pods (tenant_id, id, team_id, name) values (@tenant, gen_random_uuid(), @team, 'Pod Z')",
        ["members"] = "insert into members (tenant_id, id, name, joined_date) values (@tenant, gen_random_uuid(), 'Priya', date '2026-06-01')",
        ["roster"] = """
            insert into roster (tenant_id, id, member_id, team_id, pod_id, position, fixed_pay, from_month)
              values (@tenant, gen_random_uuid(), @member, @team, @pod, 'SalesExecutive', 1, date '2030-01-01')
            """,
        ["security_groups"] = "insert into security_groups (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'Managers')",
        ["security_group_permissions"] = """
            insert into security_group_permissions (tenant_id, security_group_id, permission_code, scope)
              values (@tenant, @group, 'members.manage', 'Company')
            """,
        ["security_group_members"] = """
            insert into security_group_members (tenant_id, security_group_id, member_id)
              values (@tenant, @group, @member)
            """,
        ["invitations"] = """
            insert into invitations (tenant_id, id, member_id, email, token_hash, status, expires_at)
              values (@tenant, gen_random_uuid(), @member, 'new@example.com', @token_hash, 'Pending', now())
            """,
        ["audit_log"] = "insert into audit_log (tenant_id, id, action, entity_type) values (@tenant, gen_random_uuid(), 'test', 'test')",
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