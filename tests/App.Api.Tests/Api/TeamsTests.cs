using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Teams;
using App.Api.Tests.Database;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-002 Teams and pods. The test clock is 15-Dec-2026, so the current month is Dec-2026.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class TeamsTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    private async Task<(TestCompany Company, ApiClient Admin)> SignedInAdminAsync()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        var client = _api.CreateApiClient();
        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        return (company, client);
    }

    private static async Task<TeamsResponse> ReadAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!;

    private static async Task<TeamResponse> AddTeamAsync(ApiClient client, string name)
    {
        var response = await client.PostAsync("/api/teams", new { name });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await ReadAsync(response)).Teams.Single(team => team.Name == name.Trim());
    }

    private static async Task<PodResponse> AddPodAsync(ApiClient client, Guid teamId, string name)
    {
        var response = await client.PostAsync($"/api/teams/{teamId}/pods", new { name });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await ReadAsync(response)).Teams.Single(team => team.Id == teamId).Pods.Single(pod => pod.Name == name);
    }

    /// <summary>Puts a new person, with an optional designation, on the roster in a team (and pod, if any) for the given months.</summary>
    private async Task AddRosterLineAsync(
        TestCompany company, Guid teamId, Guid? podId, string fromMonth, string? untilMonth, string name = "Ravi", string? designation = null)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await Sql.ExecuteAsync(
            connection,
            """
            with designation as (
              insert into designations (tenant_id, id, name) select @tenant, gen_random_uuid(), @designation::text where @designation::text is not null
              returning id),
            member as (
              insert into members (tenant_id, id, name, email, joined_date, designation_id)
                values (@tenant, gen_random_uuid(), @name, gen_random_uuid() || '@example.com', date '2026-04-01', (select id from designation))
              returning id)
            insert into roster (tenant_id, id, member_id, team_id, pod_id, fixed_pay, from_month, until_month)
              select @tenant, gen_random_uuid(), member.id, @team, @pod::uuid, 25000, @from::date, @until::date from member
            """,
            ("tenant", company.TenantId),
            ("team", teamId),
            ("pod", (object?)podId ?? DBNull.Value),
            ("name", name),
            ("designation", (object?)designation ?? DBNull.Value),
            ("from", fromMonth + "-01"),
            ("until", untilMonth is null ? DBNull.Value : untilMonth + "-01"));
    }

    private async Task<List<string>> AuditActionsAsync(TestCompany company)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var actions = await Sql.ScalarAsync<string[]>(
            connection,
            "select coalesce(array_agg(action order by created_at, action), '{}') from audit_log where tenant_id = @tenant and action like 'team.%' or tenant_id = @tenant and action like 'pod.%'",
            ("tenant", company.TenantId));
        return [.. actions!];
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-1")]
    public async Task Only_members_who_manage_teams_and_pods_can_use_the_screen()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var seEmail = await company.AddMemberAsync(database, "SE");
        using var se = _api.CreateApiClient();
        await se.SignInOkAsync(seEmail, TestCompany.Password);

        var read = await se.GetAsync("/api/teams");
        var add = await se.PostAsync("/api/teams", new { name = "Rentals" });
        var adminRead = await admin.GetAsync("/api/teams");

        read.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        add.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiClient.DetailAsync(add)).Should().Be("You don't have permission to manage teams and pods.");
        adminRead.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-1")]
    public async Task Another_companys_team_or_pod_is_not_found()
    {
        var (_, other) = await SignedInAdminAsync();
        var theirTeam = await AddTeamAsync(other, "Rentals");
        other.Dispose();
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var rename = await admin.PutAsync($"/api/teams/{theirTeam.Id}", new { name = "Mine now" });
        var remove = await admin.DeleteAsync($"/api/teams/{theirTeam.Id}/pods/{theirTeam.Pods[0].Id}");
        var list = await ReadAsync(await admin.GetAsync("/api/teams"));

        rename.StatusCode.Should().Be(HttpStatusCode.NotFound);
        remove.StatusCode.Should().Be(HttpStatusCode.NotFound);
        list.Teams.Should().BeEmpty();
    }

    [Theory, Trait("AC", "REQ-SETUP-002 AC-2")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Names_cannot_be_blank(string name)
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;

        var response = await admin.PostAsync("/api/teams", new { name });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiClient.DetailAsync(response)).Should().Be("Enter a name.");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public async Task Names_are_trimmed_and_unique_ignoring_capitals()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var rentals = await AddTeamAsync(admin, "  Rentals  ");

        var sameTeam = await admin.PostAsync("/api/teams", new { name = "rentals" });
        var samePod = await admin.PostAsync($"/api/teams/{rentals.Id}/pods", new { name = "pod a" });
        var isd = await AddTeamAsync(admin, "ISD");
        var podAInIsd = await admin.PostAsync($"/api/teams/{isd.Id}/pods", new { name = "Pod B" });

        rentals.Name.Should().Be("Rentals");
        sameTeam.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(sameTeam)).Should().Be("A team called \"rentals\" already exists.");
        samePod.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(samePod)).Should().Be("This team already has a pod called \"pod a\".");
        isd.Pods.Should().ContainSingle(pod => pod.Name == "Pod A", "two teams can each have a Pod A");
        podAInIsd.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public async Task A_removed_teams_name_can_be_used_again()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var old = await AddTeamAsync(admin, "Rentals");
        (await admin.DeleteAsync($"/api/teams/{old.Id}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var again = await admin.PostAsync("/api/teams", new { name = "Rentals" });

        again.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-3")]
    public async Task A_new_team_starts_with_pod_a_and_can_have_more_pods()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        await AddPodAsync(admin, team.Id, "Pod B");
        await AddPodAsync(admin, team.Id, "Pod C");
        var renamed = await admin.PutAsync($"/api/teams/{team.Id}/pods/{team.Pods[0].Id}", new { name = "North" });

        team.Pods.Select(pod => pod.Name).Should().Equal("Pod A");
        (await ReadAsync(renamed)).Teams.Single().Pods.Select(pod => pod.Name).Should().Equal("North", "Pod B", "Pod C");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public async Task A_team_uses_the_company_day_until_its_own_day_applies_from_the_chosen_month()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var change = await admin.PutAsync(
            $"/api/teams/{team.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });
        var after = (await ReadAsync(change)).Teams.Single();

        team.WeeklyOffChoice.Should().Be(TeamWeeklyOffChoice.CompanyDefault);
        team.WeeklyOffDay.Should().Be(DayOfWeek.Tuesday);
        change.StatusCode.Should().Be(HttpStatusCode.OK);
        after.WeeklyOffDay.Should().Be(DayOfWeek.Tuesday, "Dec-2026 keeps the old day");
        after.UpcomingWeeklyOffChanges.Should().Equal(
            new TeamWeeklyOffChangeResponse("2027-01", TeamWeeklyOffChoice.Day, DayOfWeek.Sunday));
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public async Task A_team_can_have_no_weekly_off_day_from_this_month()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var change = await admin.PutAsync(
            $"/api/teams/{team.Id}/weekly-off", new { choice = "None", fromMonth = "2026-12" });

        var after = (await ReadAsync(change)).Teams.Single();
        after.WeeklyOffChoice.Should().Be(TeamWeeklyOffChoice.None);
        after.WeeklyOffDay.Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public async Task A_weekly_off_change_cannot_start_in_a_past_month_or_miss_its_day()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var past = await admin.PutAsync($"/api/teams/{team.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2026-11" });
        var noDay = await admin.PutAsync($"/api/teams/{team.Id}/weekly-off", new { choice = "Day", fromMonth = "2027-01" });

        past.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiClient.DetailAsync(past)).Should().Be("A weekly off day change can't start in a past month.");
        noDay.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiClient.DetailAsync(noDay)).Should().Be("Choose the team's weekly off day.");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-5")]
    public async Task Renaming_a_team_changes_its_name_everywhere()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var renamed = await admin.PutAsync($"/api/teams/{team.Id}", new { name = "Rentals North" });

        (await ReadAsync(renamed)).Teams.Single().Should().Match<TeamResponse>(row => row.Id == team.Id && row.Name == "Rentals North");
    }

    [Theory, Trait("AC", "REQ-SETUP-002 AC-6")]
    [InlineData("2026-11", true)]
    [InlineData("2026-12", false)]
    public async Task A_pod_can_be_removed_only_when_nobody_is_on_the_roster_in_it_now_or_later(string untilMonth, bool canRemove)
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");
        var podB = await AddPodAsync(admin, team.Id, "Pod B");
        await AddRosterLineAsync(company, team.Id, podB.Id, "2026-04", untilMonth);

        var remove = await admin.DeleteAsync($"/api/teams/{team.Id}/pods/{podB.Id}");

        if (canRemove)
        {
            remove.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        else
        {
            remove.StatusCode.Should().Be(HttpStatusCode.Conflict);
            (await ApiClient.DetailAsync(remove)).Should().Be("Move or end the roster lines of the 1 person in Pod B first.");
        }
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-6")]
    public async Task People_starting_later_also_block_removal_and_are_counted()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");
        var podB = await AddPodAsync(admin, team.Id, "Pod B");
        await AddRosterLineAsync(company, team.Id, podB.Id, "2026-04", untilMonth: null);
        await AddRosterLineAsync(company, team.Id, podB.Id, "2027-01", untilMonth: null);

        var remove = await admin.DeleteAsync($"/api/teams/{team.Id}/pods/{podB.Id}");

        (await ApiClient.DetailAsync(remove)).Should().Be("Move or end the roster lines of the 2 people in Pod B first.");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-6")]
    public async Task A_team_cannot_be_removed_while_anyone_including_someone_in_no_pod_is_on_its_roster()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");
        await AddRosterLineAsync(company, team.Id, null, "2026-04", untilMonth: null);

        var remove = await admin.DeleteAsync($"/api/teams/{team.Id}");

        remove.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(remove)).Should().Be("Move or end the roster lines of the 1 person in Rentals first.");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-7")]
    public async Task A_removed_team_and_its_pods_leave_the_lists_but_keep_their_names_for_past_months()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var remove = await admin.DeleteAsync($"/api/teams/{team.Id}");

        (await ReadAsync(remove)).Teams.Should().BeEmpty();
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var kept = await Sql.ScalarAsync<long>(
            connection,
            """
            select count(*) from teams t join pods p on p.tenant_id = t.tenant_id and p.team_id = t.id
            where t.tenant_id = @tenant and t.name = 'Rentals' and t.deleted_at is not null and p.deleted_at is not null
            """,
            ("tenant", company.TenantId));
        kept.Should().Be(1);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-9")]
    public async Task The_last_pod_of_a_team_cannot_be_removed()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");

        var remove = await admin.DeleteAsync($"/api/teams/{team.Id}/pods/{team.Pods[0].Id}");

        remove.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(remove)).Should().Be(
            "A team needs at least one pod. Add another pod first, or remove the team.");
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-8")]
    public async Task Every_change_is_audited_and_a_save_without_a_change_writes_nothing()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");
        var podB = await AddPodAsync(admin, team.Id, "Pod B");
        await admin.PutAsync($"/api/teams/{team.Id}", new { name = "Rentals" });
        await admin.PutAsync($"/api/teams/{team.Id}", new { name = "Rentals North" });
        await admin.PutAsync($"/api/teams/{team.Id}/pods/{podB.Id}", new { name = "North" });
        await admin.PutAsync($"/api/teams/{team.Id}/weekly-off", new { choice = "CompanyDefault", fromMonth = "2027-01" });
        await admin.PutAsync($"/api/teams/{team.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });
        await admin.DeleteAsync($"/api/teams/{team.Id}/pods/{podB.Id}");
        await admin.DeleteAsync($"/api/teams/{team.Id}");

        (await AuditActionsAsync(company)).Should().BeEquivalentTo(
        [
            "team.created", "pod.created", "pod.created", "team.renamed", "pod.renamed",
            "team.weekly_off_changed", "pod.removed", "team.removed",
        ]);
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-5")]
    public async Task Each_pod_lists_its_members_this_month_by_name_with_their_designation_without_pay()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var team = await AddTeamAsync(admin, "Rentals");
        var podA = team.Pods.Single().Id;
        await AddRosterLineAsync(company, team.Id, podA, "2026-04", null, "Sana");
        await AddRosterLineAsync(company, team.Id, podA, "2026-04", null, "Priya", "Sales Executive");
        await AddRosterLineAsync(company, team.Id, podA, "2026-04", "2026-11", "Gone");

        var json = await (await admin.GetAsync("/api/teams")).Content.ReadAsStringAsync();
        var pod = (await ReadAsync(await admin.GetAsync("/api/teams"))).Teams.Single().Pods.Single();

        pod.Members.Select(member => (member.Name, member.Designation)).Should().Equal(("Priya", "Sales Executive"), ("Sana", null));
        json.Should().NotContain("fixedPay").And.NotContain("25000");
    }
}