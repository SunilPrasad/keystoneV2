using FluentAssertions;

using Npgsql;

namespace App.Api.Tests.Database;

/// <summary>AC-3.1 to AC-3.4: names, logins, emails and group links that must be unique.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class UniqueRulesTests(DatabaseFixture database)
{
    [Fact, Trait("AC", "AC-3.1")]
    public async Task Two_live_teams_cannot_share_a_name()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => AddTeamAsync(connection, company, "Rentals");

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public async Task Team_names_are_unique_ignoring_capitals()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => AddTeamAsync(connection, company, "rentals");

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public async Task Pod_names_are_unique_in_a_team_ignoring_capitals()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => AddPodAsync(connection, company, company.TeamId, "pod a");

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-3.1")]
    public async Task A_deleted_team_does_not_block_its_name()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);
        await Sql.ExecuteAsync(
            connection, "update teams set deleted_at = now() where id = @team", ("team", company.TeamId));

        var act = () => AddTeamAsync(connection, company, "Rentals");

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "AC-3.1")]
    public async Task Two_companies_can_both_have_a_rentals_team()
    {
        // Every seeded company has a team called Rentals and a pod called Pod A.
        var act = async () =>
        {
            await CompanySeed.CreateAsync(database);
            await CompanySeed.CreateAsync(database);
        };

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "AC-3.1")]
    public async Task Pod_names_are_unique_within_a_team_only()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);
        var isdTeam = await AddTeamAsync(connection, company, "ISD");

        var sameTeam = () => AddPodAsync(connection, company, company.TeamId, "Pod A");
        var otherTeam = () => AddPodAsync(connection, company, isdTeam, "Pod A");

        await sameTeam.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
        await otherTeam.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "AC-3.1")]
    public async Task Two_live_security_groups_cannot_share_a_name()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            "insert into security_groups (tenant_id, id, name) values (@tenant, gen_random_uuid(), 'Admin')",
            ("tenant", company.TenantId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "REQ-PLAT-003")]
    public async Task One_email_is_one_login_across_all_companies()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(companyB.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            """
            insert into logins (email, normalized_email, password_hash, failed_count, tenant_id, member_id)
              values (@email, lower(@email), 'x', 0, @tenant, @member)
            """,
            ("email", companyA.Email),
            ("tenant", companyB.TenantId),
            ("member", companyB.MemberId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "REQ-PLAT-003")]
    public async Task A_member_has_at_most_one_login()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            """
            insert into logins (email, normalized_email, password_hash, failed_count, tenant_id, member_id)
              values ('second@example.com', 'second@example.com', 'x', 0, @tenant, @member)
            """,
            ("tenant", company.TenantId),
            ("member", company.MemberId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-3.2")]
    public async Task A_member_email_is_unique_ignoring_capitals()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);
        await AddMemberAsync(connection, company, "Priya@Example.com");

        var act = () => AddMemberAsync(connection, company, "priya@example.COM");

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-3.3")]
    public async Task A_company_has_at_most_one_admin_group()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            "insert into security_groups (tenant_id, id, name, is_system) values (@tenant, gen_random_uuid(), 'Admin 2', true)",
            ("tenant", company.TenantId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-3.4")]
    public async Task A_permission_appears_once_per_group()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            """
            insert into security_group_permissions (tenant_id, security_group_id, permission_code, scope)
              values (@tenant, @group, 'members.view', 'Pod')
            """,
            ("tenant", company.TenantId),
            ("group", company.AdminGroupId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-3.4")]
    public async Task A_member_appears_once_per_group()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            "insert into security_group_members (tenant_id, security_group_id, member_id) values (@tenant, @group, @member)",
            ("tenant", company.TenantId),
            ("group", company.AdminGroupId),
            ("member", company.MemberId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    private static async Task<Guid> AddTeamAsync(NpgsqlConnection connection, CompanySeed company, string name)
    {
        var id = Guid.NewGuid();
        await Sql.ExecuteAsync(
            connection,
            "insert into teams (tenant_id, id, name) values (@tenant, @id, @name)",
            ("tenant", company.TenantId),
            ("id", id),
            ("name", name));
        return id;
    }

    private static Task<int> AddPodAsync(NpgsqlConnection connection, CompanySeed company, Guid team, string name) =>
        Sql.ExecuteAsync(
            connection,
            "insert into pods (tenant_id, id, team_id, name) values (@tenant, gen_random_uuid(), @team, @name)",
            ("tenant", company.TenantId),
            ("team", team),
            ("name", name));

    private static Task<int> AddMemberAsync(NpgsqlConnection connection, CompanySeed company, string email) =>
        Sql.ExecuteAsync(
            connection,
            "insert into members (tenant_id, id, name, email, joined_date) values (@tenant, gen_random_uuid(), 'Priya', @email, date '2026-04-01')",
            ("tenant", company.TenantId),
            ("email", email));
}