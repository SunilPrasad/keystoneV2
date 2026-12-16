using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Plan;
using App.Api.Features.Teams;
using App.Api.Platform.Settings;
using App.Api.Tests.Database;
using App.Domain.Organisation;
using App.Domain.Plan;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-PLAN-001 Monthly pod target. The test clock is 15-Dec-2026, so the current month is Dec-2026.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class TargetsTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    /// <summary>
    /// Team "Rentals" with Pod A (Rahul ASM 45,000 and Priya SE 25,000, so Pod Pay 70,000; Sana SC 18,000 is not in
    /// Pod Pay) and an empty Pod B, plus Meera, Senior Manager on 90,000. The Admin is signed in.
    /// </summary>
    private async Task<Setup> SetUpAsync()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        var admin = _api.CreateApiClient();
        await admin.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var created = await admin.PostAsync("/api/teams", new { name = "Rentals" });
        var team = (await created.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        var withPodB = await admin.PostAsync($"/api/teams/{team.Id}/pods", new { name = "Pod B" });
        team = (await withPodB.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        var setup = new Setup(company, admin, team.Id, team.Pods.Single(pod => pod.Name == "Pod A").Id, team.Pods.Single(pod => pod.Name == "Pod B").Id);

        await AddAsync(setup, "Rahul", Line(setup, setup.PodA, Position.Manager, 45_000m));
        await AddAsync(setup, "Priya", Line(setup, setup.PodA, Position.SalesExecutive, 25_000m));
        await AddAsync(setup, "Sana", Line(setup, setup.PodA, Position.SalesCoordinator, 18_000m));
        await AddAsync(setup, "Meera", Line(setup, null, Position.SeniorManager, 90_000m));
        return setup;
    }

    private sealed record Setup(TestCompany Company, ApiClient Admin, Guid TeamId, Guid PodA, Guid PodB) : IDisposable
    {
        public void Dispose() => Admin.Dispose();
    }

    private static object Line(Setup setup, Guid? podId, Position position, decimal pay) => new
    {
        teamId = setup.TeamId,
        podId,
        position,
        fixedPay = pay,
        inPodPay = PositionRules.InPodPayByDefault(position),
        canCloseDeals = PositionRules.CanCloseDealsByDefault(position),
    };

    private static async Task AddAsync(Setup setup, string name, object line)
    {
        var response = await setup.Admin.PostAsync(
            "/api/members", new { name, email = $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", firstLine = line });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    private static async Task<TargetsResponse> ReadAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<TargetsResponse>(ApiClient.Json))!;
    }

    private static async Task<TargetsResponse> GetAsync(ApiClient client, Setup setup, string month = "2026-12") =>
        await ReadAsync(await client.GetAsync($"/api/targets?teamId={setup.TeamId}&month={month}"));

    private static Task<HttpResponseMessage> SetPodAsync(ApiClient client, Guid podId, string month, decimal? amount) =>
        client.PutAsync($"/api/targets/pods/{podId}/override", new { month, amount });

    /// <summary>A member who can sign in, in a ready-made group, placed on the roster by the Admin.</summary>
    private async Task<ApiClient> SignedInMemberAsync(Setup setup, string group, object line)
    {
        var email = await setup.Company.AddMemberAsync(database, group);
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var memberId = await Sql.ScalarAsync<Guid>(connection, "select id from members where email = @email", ("email", email));
        var placed = await setup.Admin.PostAsync($"/api/members/{memberId}/roster", new { fromMonth = "2026-12", line });
        placed.StatusCode.Should().Be(HttpStatusCode.OK, await placed.Content.ReadAsStringAsync());
        var client = _api.CreateApiClient();
        await client.SignInOkAsync(email, TestCompany.Password);
        return client;
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-1")]
    public async Task A_pods_target_is_seven_times_its_pod_pay()
    {
        using var setup = await SetUpAsync();

        var screen = await GetAsync(setup.Admin, setup);

        var podA = screen.Pods.Single(pod => pod.PodName == "Pod A");
        podA.Should().Match<PodTargetResponse>(pod =>
            pod.PodPay == 70_000m && pod.Computed == 490_000m && pod.Override == null && pod.Used == 490_000m && pod.AsmName == "Rahul");
        screen.Settings!.TargetMultiple.Should().Be(7m);
        screen.Settings.FromMonth.Should().BeNull("the team still uses the defaults");
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-2")]
    public async Task Only_lines_in_pod_pay_count_and_a_senior_managers_pay_counts_toward_no_target()
    {
        using var setup = await SetUpAsync();

        var screen = await GetAsync(setup.Admin, setup);

        screen.Pods.Single(pod => pod.PodName == "Pod A").PodPay.Should().Be(70_000m, "Sana (SC) is not in Pod Pay");
        screen.Team!.Computed.Should().Be(490_000m, "Meera's 90,000 counts toward no target");
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-3")]
    public async Task An_override_replaces_the_computed_target_until_it_is_cleared()
    {
        using var setup = await SetUpAsync();

        var set = await ReadAsync(await SetPodAsync(setup.Admin, setup.PodB, "2027-01", 350_000m));
        var cleared = await ReadAsync(await SetPodAsync(setup.Admin, setup.PodB, "2027-01", null));
        var december = await GetAsync(setup.Admin, setup);

        set.Month.Should().Be("2027-01");
        set.Pods.Single(pod => pod.PodName == "Pod B").Should().Match<PodTargetResponse>(pod =>
            pod.Computed == 0m && pod.Override == 350_000m && pod.Used == 350_000m && pod.Warnings.Count == 0);
        cleared.Pods.Single(pod => pod.PodName == "Pod B").Should().Match<PodTargetResponse>(pod => pod.Override == null && pod.Used == 0m);
        december.Pods.Single(pod => pod.PodName == "Pod B").Override.Should().BeNull("an override is for one month only");
    }

    [Theory, Trait("AC", "REQ-PLAN-001 AC-3")]
    [InlineData("-1")]
    [InlineData("10.555")]
    public async Task An_override_is_zero_or_more_to_the_paisa(string amount)
    {
        using var setup = await SetUpAsync();

        var response = await SetPodAsync(setup.Admin, setup.PodA, "2027-01", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(TargetEndpoints.AmountMessage);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-4")]
    public async Task The_team_target_is_the_sum_of_pod_targets_unless_the_team_has_an_override()
    {
        using var setup = await SetUpAsync();
        await SetPodAsync(setup.Admin, setup.PodB, "2027-01", 350_000m);

        var summed = await GetAsync(setup.Admin, setup, "2027-01");
        var overridden = await ReadAsync(await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/override", new { month = "2027-01", amount = 900_000m }));

        summed.Team.Should().Be(new TeamTargetResponse(840_000m, null, 840_000m, true));
        overridden.Team.Should().Be(new TeamTargetResponse(840_000m, 900_000m, 900_000m, true));
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-5")]
    public async Task Targets_change_for_this_month_or_later_only()
    {
        using var setup = await SetUpAsync();

        var pod = await SetPodAsync(setup.Admin, setup.PodA, "2026-11", 500_000m);
        var team = await setup.Admin.PutAsync($"/api/targets/teams/{setup.TeamId}/override", new { month = "2026-11", amount = 1m });
        var settings = await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings", new { fromMonth = "2026-11", targetMultiple = 8m, buildingFrom = 5m, excellentFrom = 10m });
        var november = await GetAsync(setup.Admin, setup, "2026-11");
        var thisMonth = await SetPodAsync(setup.Admin, setup.PodA, "2026-12", 500_000m);

        foreach (var response in new[] { pod, team, settings })
        {
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain(TargetEndpoints.PastMonthMessage);
        }

        november.Editable.Should().BeFalse();
        november.Pods.Should().OnlyContain(row => !row.CanSet);
        november.Team!.CanSet.Should().BeFalse();
        thisMonth.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-6")]
    public async Task Settings_apply_from_a_month_and_earlier_months_keep_theirs()
    {
        using var setup = await SetUpAsync();

        var february = await ReadAsync(await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings", new { fromMonth = "2027-02", targetMultiple = 8m, buildingFrom = 6m, excellentFrom = 12m }));
        var january = await GetAsync(setup.Admin, setup, "2027-01");

        february.Settings.Should().Match<TargetSettingsResponse>(settings => settings.TargetMultiple == 8m && settings.FromMonth == "2027-02");
        february.Pods.Single(pod => pod.PodName == "Pod A").Computed.Should().Be(560_000m);
        january.Pods.Single(pod => pod.PodName == "Pod A").Computed.Should().Be(490_000m);
        january.Settings!.Upcoming.Should().ContainSingle().Which.Should().Be(new TargetSettingsChangeResponse("2027-02", 8m, 6m, 12m, 20_000m));
    }

    [Theory, Trait("AC", "REQ-PLAN-001 AC-6")]
    [InlineData(7, 7, 10)]
    [InlineData(7, 5, 6)]
    [InlineData(0, 0, 10)]
    public async Task Zone_limits_must_rise(decimal multiple, decimal building, decimal excellent)
    {
        using var setup = await SetUpAsync();

        var response = await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings", new { fromMonth = "2027-01", targetMultiple = multiple, buildingFrom = building, excellentFrom = excellent });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(TargetEndpoints.SettingsMessage);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-7")]
    public async Task Zones_follow_the_target_used()
    {
        using var setup = await SetUpAsync();

        var screen = await ReadAsync(await SetPodAsync(setup.Admin, setup.PodB, "2026-12", 350_000m));

        screen.Pods.Single(pod => pod.PodName == "Pod A").Zones.Should().Be(new TargetZones(350_000m, 490_000m, 700_000m));
        screen.Pods.Single(pod => pod.PodName == "Pod B").Zones.Should().Be(new TargetZones(250_000m, 350_000m, 500_000m));
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-9")]
    public async Task Only_members_who_set_targets_can_change_them()
    {
        using var setup = await SetUpAsync();
        using var asm = await SignedInMemberAsync(setup, "ASM", Line(setup, setup.PodB, Position.Manager, 40_000m));

        var response = await SetPodAsync(asm, setup.PodB, "2027-01", 1m);
        var screen = await GetAsync(asm, setup);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiClient.DetailAsync(response)).Should().Be(TargetEndpoints.SetDeniedMessage);
        screen.Pods.Should().OnlyContain(row => !row.CanSet);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-9")]
    public async Task A_senior_manager_sets_targets_for_their_own_team_only()
    {
        using var setup = await SetUpAsync();
        var isd = (await (await setup.Admin.PostAsync("/api/teams", new { name = "ISD" })).Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!
            .Teams.Single(team => team.Name == "ISD");
        using var senior = await SignedInMemberAsync(setup, "Senior Manager", Line(setup, null, Position.SeniorManager, 1_00_000m));

        var own = await SetPodAsync(senior, setup.PodA, "2027-01", 500_000m);
        var settings = await senior.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings", new { fromMonth = "2027-01", targetMultiple = 8m, buildingFrom = 5m, excellentFrom = 10m });
        var other = await SetPodAsync(senior, isd.Pods.Single().Id, "2027-01", 500_000m);

        own.StatusCode.Should().Be(HttpStatusCode.OK);
        settings.StatusCode.Should().Be(HttpStatusCode.OK);
        other.StatusCode.Should().Be(HttpStatusCode.NotFound, "another team's pod isn't in their part of the company");
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-10")]
    public async Task Members_see_the_targets_of_the_pods_they_can_see_and_pod_pay_only_with_view_fixed_pay()
    {
        using var setup = await SetUpAsync();
        using var asm = await SignedInMemberAsync(setup, "ASM", Line(setup, setup.PodB, Position.Manager, 40_000m));
        using var senior = await SignedInMemberAsync(setup, "Senior Manager", Line(setup, null, Position.SeniorManager, 1_00_000m));

        var asmView = await GetAsync(asm, setup);
        var seniorView = await GetAsync(senior, setup);

        asmView.Pods.Should().ContainSingle().Which.Should().Match<PodTargetResponse>(pod =>
            pod.PodName == "Pod B" && pod.PodPay == null && pod.Computed == 280_000m);
        asmView.Team.Should().BeNull("an ASM sees only their pod");
        seniorView.Pods.Select(pod => pod.PodPay).Should().Equal(70_000m, 40_000m);
        seniorView.Team.Should().NotBeNull();
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-11")]
    public async Task A_pod_with_no_pod_pay_shows_a_warning()
    {
        using var setup = await SetUpAsync();

        var screen = await GetAsync(setup.Admin, setup, "2027-01");

        screen.Pods.Single(pod => pod.PodName == "Pod B").Warnings.Should().Equal(
            "Pod B has no Pod Pay in Jan-2027, so its target is ₹0. Set an override or check the roster.");
        screen.Pods.Single(pod => pod.PodName == "Pod A").Warnings.Should().BeEmpty();
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-12")]
    public async Task Every_override_and_settings_change_is_audited_with_before_and_after()
    {
        using var setup = await SetUpAsync();
        await SetPodAsync(setup.Admin, setup.PodA, "2027-01", 500_000m);
        await SetPodAsync(setup.Admin, setup.PodA, "2027-01", null);
        await setup.Admin.PutAsync($"/api/targets/teams/{setup.TeamId}/override", new { month = "2027-01", amount = 900_000m });
        await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings", new { fromMonth = "2027-02", targetMultiple = 8m, buildingFrom = 5m, excellentFrom = 10m });

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var rows = await Sql.ScalarAsync<string[]>(
            connection,
            """
            select array_agg(action || ':' || entity_type || ':' || coalesce(before->>'override', '-') || '>' || coalesce(after->>'override', '-'))
                   filter (where action = 'target.override_changed')
            from audit_log where tenant_id = @tenant
            """,
            ("tenant", setup.Company.TenantId));
        var settings = await Sql.ScalarAsync<string>(
            connection,
            "select (before->>'multiple') || '>' || (after->>'multiple') from audit_log where tenant_id = @tenant and action = 'target.settings_changed'",
            ("tenant", setup.Company.TenantId));

        rows.Should().HaveCount(3);
        rows.Should().Contain(row => row.StartsWith("target.override_changed:team:", StringComparison.Ordinal));
        settings.Should().Be("7>8");
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-9")]
    public async Task Another_companys_pod_is_not_found_and_signed_out_callers_get_401()
    {
        using var other = await SetUpAsync();
        using var setup = await SetUpAsync();
        using var signedOut = _api.CreateApiClient();

        var change = await SetPodAsync(setup.Admin, other.PodA, "2027-01", 1m);
        var read = await setup.Admin.GetAsync($"/api/targets?teamId={other.TeamId}");
        var anonymous = await signedOut.GetAsync("/api/targets");

        change.StatusCode.Should().Be(HttpStatusCode.NotFound);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_financial_year_locks_once_someone_records_a_target()
    {
        using var setup = await SetUpAsync();
        await using var context = TestCompany.SuperuserContext(database, setup.Company.TenantId);
        var financialYearLock = new FinancialYearLock(context);

        var before = await financialYearLock.IsLockedAsync(CancellationToken.None);
        await SetPodAsync(setup.Admin, setup.PodA, "2027-01", 500_000m);
        var after = await financialYearLock.IsLockedAsync(CancellationToken.None);

        before.Should().BeFalse("computed targets don't count");
        after.Should().BeTrue();
    }
}