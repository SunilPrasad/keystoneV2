using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Members;
using App.Api.Features.Teams;
using App.Api.Tests.Database;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-003 Members and roster. The test clock is 15-Dec-2026, so the current month is Dec-2026.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class MembersTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    /// <summary>A company with team "Rentals" holding Pod A and Pod B, and its Admin signed in.</summary>
    private async Task<Setup> SetUpAsync()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        var admin = _api.CreateApiClient();
        await admin.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var created = await admin.PostAsync("/api/teams", new { name = "Rentals" });
        var team = (await created.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        var withPodB = await admin.PostAsync($"/api/teams/{team.Id}/pods", new { name = "Pod B" });
        team = (await withPodB.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        return new Setup(company, admin, team.Id, team.Pods.Single(pod => pod.Name == "Pod A").Id, team.Pods.Single(pod => pod.Name == "Pod B").Id);
    }

    private sealed record Setup(TestCompany Company, ApiClient Admin, Guid TeamId, Guid PodA, Guid PodB) : IDisposable
    {
        public void Dispose() => Admin.Dispose();
    }

    private static object Line(Guid teamId, Guid? podId, Position position, decimal pay, bool? inPodPay = null) => new
    {
        teamId,
        podId,
        position,
        fixedPay = pay,
        inPodPay = inPodPay ?? PositionRules.InPodPayByDefault(position),
        canCloseDeals = PositionRules.CanCloseDealsByDefault(position),
    };

    private static async Task<MemberDetail> AddAsync(
        ApiClient client, string name, object? firstLine, string? startMonth = null, string? email = null)
    {
        var response = await client.PostAsync(
            "/api/members", new { name, email = email ?? $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", firstLine, startMonth });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return await DetailAsync(response);
    }

    private static async Task<MemberDetail> DetailAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json))!;

    private static async Task<MembersResponse> ListAsync(ApiClient client)
    {
        var response = await client.GetAsync("/api/members");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<MembersResponse>(ApiClient.Json))!;
    }

    /// <summary>A member who can sign in, in a ready-made group, placed on the roster by the Admin.</summary>
    private async Task<(ApiClient Client, Guid MemberId)> SignedInMemberAsync(Setup setup, string group, object? line)
    {
        var email = await setup.Company.AddMemberAsync(database, group);
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var memberId = await Sql.ScalarAsync<Guid>(connection, "select id from members where email = @email", ("email", email));
        if (line is not null)
        {
            var placed = await setup.Admin.PostAsync($"/api/members/{memberId}/roster", new { fromMonth = "2026-12", line });
            placed.StatusCode.Should().Be(HttpStatusCode.OK, await placed.Content.ReadAsStringAsync());
        }

        var client = _api.CreateApiClient();
        await client.SignInOkAsync(email, TestCompany.Password);
        return (client, memberId);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-1")]
    public async Task Only_members_who_manage_members_can_add_or_change_members()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        var (se, _) = await SignedInMemberAsync(setup, "SE", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        using var _ = se;

        var add = await se.PostAsync("/api/members", new { name = "Neha", email = "neha@example.com" });
        var change = await se.PostAsync($"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-01", line = Line(setup.TeamId, setup.PodA, Position.Manager, 50_000m) });
        var list = await ListAsync(se);

        add.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiClient.DetailAsync(add)).Should().Be(MemberEndpoints.ManageDeniedMessage);
        change.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        list.CanAdd.Should().BeFalse();
        list.Members.Should().ContainSingle("an SE sees only themselves").Which.IsMe.Should().BeTrue();
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-1")]
    public async Task Fixed_pay_and_pod_pay_are_hidden_from_members_who_cannot_view_fixed_pay()
    {
        using var setup = await SetUpAsync();
        await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        await AddAsync(setup.Admin, "Meena", Line(setup.TeamId, setup.PodB, Position.SalesExecutive, 30_000m));
        var (asm, _) = await SignedInMemberAsync(setup, "ASM", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        var (senior, _) = await SignedInMemberAsync(setup, "Senior Manager", Line(setup.TeamId, null, Position.SeniorManager, 90_000m));
        using var _ = asm;
        using var __ = senior;

        var asmView = await ListAsync(asm);
        var seniorView = await ListAsync(senior);

        asmView.Members.Select(member => member.Name).Should().Contain("Rahul").And.NotContain("Meena", "an ASM sees their own pod");
        asmView.Members.Should().OnlyContain(member => member.FixedPay == null);
        asmView.Pods.Should().OnlyContain(pod => pod.PodPay == null);
        seniorView.Members.Select(member => member.Name).Should().Contain(["Rahul", "Meena"]);
        seniorView.Members.Single(member => member.Name == "Meena").FixedPay.Should().Be(30_000m);
        seniorView.Pods.Single(pod => pod.PodName == "Pod A").PodPay.Should().Be(65_000m);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-1")]
    public async Task Another_companys_member_is_not_found()
    {
        using var other = await SetUpAsync();
        var theirs = await AddAsync(other.Admin, "Rahul", null);
        using var setup = await SetUpAsync();

        var read = await setup.Admin.GetAsync($"/api/members/{theirs.Id}");
        var change = await setup.Admin.PutAsync($"/api/members/{theirs.Id}", new { name = "Mine", email = "mine@example.com" });

        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        change.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListAsync(setup.Admin)).Members.Should().NotContain(member => member.Id == theirs.Id);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-1")]
    public async Task Signed_out_callers_get_401()
    {
        using var client = _api.CreateApiClient();

        var response = await client.GetAsync("/api/members");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-2")]
    public async Task Nobody_changes_their_own_roster_line_or_weekly_off_day()
    {
        using var setup = await SetUpAsync();

        var line = await setup.Admin.PostAsync(
            $"/api/members/{setup.Company.AdminMemberId}/roster",
            new { fromMonth = "2027-01", line = Line(setup.TeamId, null, Position.SeniorManager, 1_00_000m) });
        var weeklyOff = await setup.Admin.PutAsync(
            $"/api/members/{setup.Company.AdminMemberId}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });
        var fromPod = await setup.Admin.PostAsync($"/api/members/{setup.Company.AdminMemberId}/remove-from-pod", null);
        var fromCompany = await setup.Admin.PostAsync($"/api/members/{setup.Company.AdminMemberId}/remove", null);

        foreach (var response in new[] { line, weeklyOff, fromPod, fromCompany })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await ApiClient.DetailAsync(response)).Should().Be("Ask someone else to change your own pay or position.");
        }
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-3")]
    public async Task Adding_a_member_starts_them_this_month_with_their_first_roster_line()
    {
        using var setup = await SetUpAsync();

        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        rahul.JoinedDate.Should().Be(new DateOnly(2026, 12, 1));
        var line = rahul.History.Should().ContainSingle().Subject;
        line.FromMonth.Should().Be("2026-12");
        line.UntilMonth.Should().BeNull();
        line.PodName.Should().Be("Pod A");
        line.Position.Should().Be(Position.Manager);
        line.FixedPay.Should().Be(40_000m);
        line.InPodPay.Should().BeTrue();
        line.CanCloseDeals.Should().BeTrue();
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-3")]
    public async Task A_pod_place_can_start_in_a_later_month_but_never_a_past_one()
    {
        using var setup = await SetUpAsync();

        var later = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m), startMonth: "2027-02");
        var past = await setup.Admin.PostAsync(
            "/api/members",
            new { name = "Vikram", email = "vikram@example.com", firstLine = Line(setup.TeamId, setup.PodB, Position.Manager, 40_000m), startMonth = "2026-11" });

        later.JoinedDate.Should().Be(new DateOnly(2026, 12, 1), "they are in the company from this month");
        later.History.Single().FromMonth.Should().Be("2027-02");
        (await ListAsync(setup.Admin)).Members.Single(member => member.Id == later.Id).PodId.Should().BeNull("December has no pod place");
        past.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await past.Content.ReadAsStringAsync()).Should().Contain(MemberEndpoints.ChangePastMonthMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-3")]
    public async Task Someone_outside_sales_is_a_member_with_no_roster_line()
    {
        using var setup = await SetUpAsync();

        var accountant = await AddAsync(setup.Admin, "Kiran", null);

        accountant.History.Should().BeEmpty();
        (await ListAsync(setup.Admin)).Members.Single(member => member.Id == accountant.Id).TeamId.Should().BeNull();
    }

    [Theory, Trait("AC", "REQ-SETUP-003 AC-3")]
    [InlineData("", "rahul@example.com", "Enter the member's name.")]
    [InlineData("Rahul", "", "Enter a valid email address.")]
    [InlineData("Rahul", "not-an-email", "Enter a valid email address.")]
    public async Task Name_and_email_are_required(string name, string email, string message)
    {
        using var setup = await SetUpAsync();

        var response = await setup.Admin.PostAsync("/api/members", new { name, email });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(message);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-3")]
    public async Task Email_is_unique_in_the_company_ignoring_capitals()
    {
        using var setup = await SetUpAsync();
        await AddAsync(setup.Admin, "Rahul", null, email: "rahul@example.com");

        var response = await setup.Admin.PostAsync("/api/members", new { name = "Rahul K", email = "RAHUL@example.com" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(response)).Should().Be("Someone in this company already uses RAHUL@example.com.");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-3")]
    public async Task A_position_other_than_senior_manager_needs_a_pod_in_the_team()
    {
        using var setup = await SetUpAsync();

        var response = await setup.Admin.PostAsync(
            "/api/members", new { name = "Rahul", email = "rahul@example.com", firstLine = Line(setup.TeamId, null, Position.SalesExecutive, 25_000m) });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(MemberEndpoints.PodNeededMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-4")]
    public async Task A_pay_rise_from_february_ends_the_first_line_in_january()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var response = await setup.Admin.PostAsync(
            $"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-02", line = Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m) });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = (await DetailAsync(response)).History;
        history.Select(line => (line.FromMonth, line.UntilMonth, line.FixedPay)).Should().Equal(
            ("2027-02", null, 45_000m),
            ("2026-12", "2027-01", 40_000m));
        (await ListAsync(setup.Admin)).Members.Count(member => member.Name == "Rahul").Should().Be(1, "Rahul stays one member");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-4")]
    public async Task A_change_can_start_this_month_but_never_in_a_past_month()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var past = await setup.Admin.PostAsync(
            $"/api/members/{rahul.Id}/roster", new { fromMonth = "2026-11", line = Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m) });
        var now = await setup.Admin.PostAsync(
            $"/api/members/{rahul.Id}/roster", new { fromMonth = "2026-12", line = Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m) });

        past.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await past.Content.ReadAsStringAsync()).Should().Contain(MemberEndpoints.ChangePastMonthMessage);
        now.StatusCode.Should().Be(HttpStatusCode.OK);
        (await DetailAsync(now)).History.Should().ContainSingle().Which.FixedPay.Should().Be(45_000m, "a change this month replaces this month's line");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-5")]
    public async Task Removing_from_a_pod_keeps_this_month_and_ends_the_place_from_next_month()
    {
        using var setup = await SetUpAsync();
        var priya = await AddAsync(setup.Admin, "Priya", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        await setup.Admin.PostAsync($"/api/members/{priya.Id}/roster", new { fromMonth = "2027-03", line = Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 30_000m) });

        var response = await setup.Admin.PostAsync($"/api/members/{priya.Id}/remove-from-pod", null);
        var again = await setup.Admin.PostAsync($"/api/members/{priya.Id}/remove-from-pod", null);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await DetailAsync(response);
        detail.LeftDate.Should().BeNull("she stays in the company");
        detail.History.Should().ContainSingle("the planned March change is dropped").Which.UntilMonth.Should().Be("2026-12");
        (await ListAsync(setup.Admin)).Pods.Single(pod => pod.PodName == "Pod A").PodPay.Should().Be(25_000m, "December still counts her");
        again.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await again.Content.ReadAsStringAsync()).Should().Contain(MemberEndpoints.NotInPodMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-5")]
    public async Task Removing_from_the_company_counts_this_month_then_hides_them()
    {
        using var setup = await SetUpAsync();
        var priya = await AddAsync(setup.Admin, "Priya", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));

        var response = await setup.Admin.PostAsync($"/api/members/{priya.Id}/remove", null);
        var change = await setup.Admin.PostAsync(
            $"/api/members/{priya.Id}/roster", new { fromMonth = "2027-01", line = Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 30_000m) });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await DetailAsync(response);
        detail.LeftDate.Should().Be(new DateOnly(2026, 12, 31));
        detail.History.Single().UntilMonth.Should().Be("2026-12");
        var list = await ListAsync(setup.Admin);
        list.Members.Should().NotContain(member => member.Id == priya.Id);
        list.Pods.Single(pod => pod.PodName == "Pod A").PodPay.Should().Be(25_000m, "December still counts her");
        change.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await change.Content.ReadAsStringAsync()).Should().Contain("Priya has been removed from the company.");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-6")]
    public async Task A_pod_can_have_only_one_asm_in_any_month()
    {
        using var setup = await SetUpAsync();
        await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var response = await setup.Admin.PostAsync(
            "/api/members",
            new { name = "Vikram", email = "vikram@example.com", firstLine = Line(setup.TeamId, setup.PodA, Position.Manager, 42_000m), startMonth = "2027-02" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(response)).Should().Be("Pod A already has an ASM (Rahul) in Feb-2027.");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-6")]
    public async Task A_pod_with_no_asm_this_month_shows_a_warning()
    {
        using var setup = await SetUpAsync();
        await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var pods = (await ListAsync(setup.Admin)).Pods;

        pods.Single(pod => pod.PodName == "Pod A").Should().Match<PodSummary>(pod => pod.AsmName == "Rahul" && pod.Warnings.Count == 0);
        pods.Single(pod => pod.PodName == "Pod B").Warnings.Should().Equal("Pod B has no ASM in Dec-2026.");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-7")]
    public async Task Pod_pay_is_the_fixed_pay_of_the_lines_in_pod_pay()
    {
        using var setup = await SetUpAsync();
        await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m));
        await AddAsync(setup.Admin, "Priya", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        await AddAsync(setup.Admin, "Sana", Line(setup.TeamId, setup.PodA, Position.SalesCoordinator, 18_000m));

        var podA = (await ListAsync(setup.Admin)).Pods.Single(pod => pod.PodName == "Pod A");

        podA.PodPay.Should().Be(70_000m);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-8")]
    public async Task Someone_in_pod_pay_with_no_fixed_pay_shows_a_warning()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 0m));

        var expected = "Rahul adds nothing to Pod Pay, so the pod's target won't include them.";

        rahul.Warnings.Should().Equal(expected);
        (await ListAsync(setup.Admin)).Pods.Single(pod => pod.PodName == "Pod A").Warnings.Should().Equal(expected);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-9")]
    public async Task A_change_before_a_later_line_replaces_it_so_lines_never_overlap()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        await setup.Admin.PostAsync($"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-04", line = Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m) });

        var response = await setup.Admin.PostAsync(
            $"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-02", line = Line(setup.TeamId, setup.PodB, Position.SalesExecutive, 30_000m) });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var history = (await DetailAsync(response)).History;
        history.Select(line => (line.FromMonth, line.UntilMonth, line.PodName)).Should().Equal(
            ("2027-02", null, "Pod B"),
            ("2026-12", "2027-01", "Pod A"));
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-10")]
    public async Task Every_add_and_change_is_audited_with_before_and_after()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        await setup.Admin.PostAsync($"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-02", line = Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m) });
        await setup.Admin.PutAsync($"/api/members/{rahul.Id}", new { name = "Rahul Sharma", email = rahul.Email });
        await setup.Admin.PutAsync($"/api/members/{rahul.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });
        await setup.Admin.PostAsync($"/api/members/{rahul.Id}/remove-from-pod", null);
        await setup.Admin.PostAsync($"/api/members/{rahul.Id}/remove", null);

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var rows = await Sql.ScalarAsync<string[]>(
            connection,
            """
            select array_agg(action || ':' || (before is not null) || ':' || (after is not null) order by created_at)
            from audit_log where tenant_id = @tenant and entity_id = @member
            """,
            ("tenant", setup.Company.TenantId),
            ("member", rahul.Id));
        var pay = await Sql.ScalarAsync<string>(
            connection,
            "select before::text || ' => ' || after::text from audit_log where tenant_id = @tenant and action = 'roster.changed'",
            ("tenant", setup.Company.TenantId));

        // The test clock is frozen, so the rows share a time; compare them as a set.
        rows.Should().BeEquivalentTo(
            "member.created:false:true",
            "roster.changed:true:true",
            "member.updated:true:true",
            "member.weekly_off_changed:true:true",
            "member.removed_from_pod:true:true",
            "member.removed:true:true");
        pay.Should().Contain("40000").And.Contain("45000");
    }

    [Fact]
    public async Task A_members_weekly_off_day_follows_their_team_until_changed()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var past = await setup.Admin.PutAsync($"/api/members/{rahul.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2026-11" });
        var future = await setup.Admin.PutAsync($"/api/members/{rahul.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });

        rahul.WeeklyOffChoice.Should().Be(MemberWeeklyOffChoice.TeamDefault);
        past.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await DetailAsync(future)).UpcomingWeeklyOffChanges.Should().ContainSingle().Which.Day.Should().Be(DayOfWeek.Sunday);
    }

    // ---- REQ-SETUP-003b: list details and change history ----

    [Fact, Trait("AC", "REQ-SETUP-003b AC-1")]
    public async Task Each_row_shows_the_roster_details_this_month()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        await AddAsync(setup.Admin, "Sana", Line(setup.TeamId, setup.PodA, Position.SalesCoordinator, 18_000m));
        await setup.Admin.PutAsync($"/api/members/{rahul.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2026-12" });

        var rows = (await ListAsync(setup.Admin)).Members;

        rows.Single(row => row.Name == "Rahul").Should().Match<MemberRow>(row =>
            row.InPodPay == true && row.CanCloseDeals == true && row.WeeklyOffDay == DayOfWeek.Sunday && row.JoinedDate == new DateOnly(2026, 12, 1));
        rows.Single(row => row.Name == "Sana").Should().Match<MemberRow>(row => row.InPodPay == false && row.CanCloseDeals == false);
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-3")]
    public async Task The_member_page_lists_every_change_with_who_made_it()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        await setup.Admin.PutAsync($"/api/members/{rahul.Id}", new { name = "Rahul Sharma", email = rahul.Email });
        await setup.Admin.PutAsync($"/api/members/{rahul.Id}/weekly-off", new { choice = "Day", day = "Sunday", fromMonth = "2027-01" });

        await setup.Admin.PostAsync($"/api/members/{rahul.Id}/remove-from-pod", null);

        var detail = await DetailAsync(await setup.Admin.PostAsync($"/api/members/{rahul.Id}/remove", null));

        detail.Changes.Select(change => change.Kind).Should().BeEquivalentTo(
            [
                MemberChangeKind.Added, MemberChangeKind.DetailsEdited, MemberChangeKind.WeeklyOffChanged,
                MemberChangeKind.RemovedFromPod, MemberChangeKind.RemovedFromCompany,
            ]);
        detail.Changes.Should().OnlyContain(change => change.ChangedBy == "Asha Admin");
        detail.Changes.Single(change => change.Kind == MemberChangeKind.DetailsEdited).Items
            .Should().Equal(new MemberChangeItem("name", "Rahul", "Rahul Sharma"));
        detail.Changes.Single(change => change.Kind == MemberChangeKind.WeeklyOffChanged).Should().Match<MemberChange>(change =>
            change.FromMonth == "2027-01" && change.Items.Single().Before == "TeamDefault" && change.Items.Single().After == "Sunday");
        detail.Changes.Where(change => change.Kind is MemberChangeKind.RemovedFromPod or MemberChangeKind.RemovedFromCompany)
            .Should().OnlyContain(change => change.FromMonth == "2027-01" && change.Items.Count == 0, "both take effect from next month");
        detail.Changes.Single(change => change.Kind == MemberChangeKind.Added).Items.Select(item => item.Field)
            .Should().Equal("joined", "team", "pod", "position", "pay", "inPodPay", "canCloseDeals");
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-4")]
    public async Task A_pay_rise_shows_only_the_pay_change()
    {
        using var setup = await SetUpAsync();
        var rahul = await AddAsync(setup.Admin, "Rahul", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));

        var detail = await DetailAsync(await setup.Admin.PostAsync(
            $"/api/members/{rahul.Id}/roster", new { fromMonth = "2027-02", line = Line(setup.TeamId, setup.PodA, Position.Manager, 45_000m) }));

        var change = detail.Changes.Single(change => change.Kind == MemberChangeKind.RosterChanged);
        change.FromMonth.Should().Be("2027-02");
        change.Items.Should().Equal(new MemberChangeItem("pay", "40000.00", "45000.00"));
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-4")]
    public async Task A_pod_move_and_tick_change_show_what_differs()
    {
        using var setup = await SetUpAsync();
        var priya = await AddAsync(setup.Admin, "Priya", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));

        var detail = await DetailAsync(await setup.Admin.PostAsync(
            $"/api/members/{priya.Id}/roster",
            new { fromMonth = "2027-01", line = Line(setup.TeamId, setup.PodB, Position.SalesExecutive, 25_000m, inPodPay: false) }));

        detail.Changes.Single(change => change.Kind == MemberChangeKind.RosterChanged).Items.Should().Equal(
            new MemberChangeItem("pod", "Pod A", "Pod B"),
            new MemberChangeItem("inPodPay", "true", "false"));
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-5")]
    public async Task Pay_is_left_out_of_the_history_for_viewers_who_cannot_see_pay()
    {
        using var setup = await SetUpAsync();
        var priya = await AddAsync(setup.Admin, "Priya", Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 25_000m));
        await setup.Admin.PostAsync($"/api/members/{priya.Id}/roster", new { fromMonth = "2027-02", line = Line(setup.TeamId, setup.PodA, Position.SalesExecutive, 30_000m) });
        var (asm, _) = await SignedInMemberAsync(setup, "ASM", Line(setup.TeamId, setup.PodA, Position.Manager, 40_000m));
        using var _ = asm;

        var response = await asm.GetAsync($"/api/members/{priya.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var detail = await DetailAsync(response);
        detail.Changes.Should().HaveCount(2);
        detail.Changes.SelectMany(change => change.Items).Should().NotContain(item => item.Field == "pay");
        (await response.Content.ReadAsStringAsync()).Should().NotContain("25000").And.NotContain("30000");
    }
}