using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Deals;
using App.Api.Features.Teams;
using App.Api.Platform.Settings;
using App.Api.Tests.Database;
using App.Domain.Deals;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-DEAL-001 Log a deal. The test clock is 15-Dec-2026, so deals are logged for 1–15 Dec-2026.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class DealsTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    /// <summary>
    /// Team "Rentals": Pod A with Rahul (ASM 45,000), Priya (SE 25,000) and Sana (SC 18,000, can't close deals), so
    /// Pod A's target is 7 × 70,000 = 4,90,000; Pod B with Vikram (SE 30,000); Meera, Senior Manager. Admin signed in.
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
        var podA = team.Pods.Single(pod => pod.Name == "Pod A").Id;
        var podB = team.Pods.Single(pod => pod.Name == "Pod B").Id;

        var people = new Dictionary<string, Guid>
        {
            ["Rahul"] = await AddAsync(admin, "Rahul", Line(team.Id, podA, Position.Manager, 45_000m)),
            ["Priya"] = await AddAsync(admin, "Priya", Line(team.Id, podA, Position.SalesExecutive, 25_000m)),
            ["Sana"] = await AddAsync(admin, "Sana", Line(team.Id, podA, Position.SalesCoordinator, 18_000m)),
            ["Vikram"] = await AddAsync(admin, "Vikram", Line(team.Id, podB, Position.SalesExecutive, 30_000m)),
            ["Meera"] = await AddAsync(admin, "Meera", Line(team.Id, null, Position.SeniorManager, 90_000m)),
        };
        return new Setup(company, admin, team.Id, podA, podB, people);
    }

    private sealed record Setup(TestCompany Company, ApiClient Admin, Guid TeamId, Guid PodA, Guid PodB, Dictionary<string, Guid> People) : IDisposable
    {
        public void Dispose() => Admin.Dispose();
    }

    private static object Line(Guid teamId, Guid? podId, Position position, decimal pay, bool? canCloseDeals = null) => new
    {
        teamId,
        podId,
        position,
        fixedPay = pay,
        inPodPay = PositionRules.InPodPayByDefault(position),
        canCloseDeals = canCloseDeals ?? PositionRules.CanCloseDealsByDefault(position),
    };

    private static async Task<Guid> AddAsync(ApiClient admin, string name, object line)
    {
        var response = await admin.PostAsync(
            "/api/members", new { name, email = $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", firstLine = line });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<IdOnly>(ApiClient.Json))!.Id;
    }

    private sealed record IdOnly(Guid Id);

    private static object Deal(
        Guid closedBy,
        DealType type = DealType.Intake,
        decimal gross = 50_000m,
        decimal? share = null,
        string date = "2026-12-10",
        string property = "Flat 4B, Palm Court",
        Guid? coordinator = null) => new
        {
            dealDate = date,
            property,
            renter = "R. Shah",
            type,
            gross,
            sharePercent = share,
            closedByMemberId = closedBy,
            coordinatorMemberId = coordinator,
        };

    private static async Task<DealsResponse> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DealsResponse>(ApiClient.Json))!;
    }

    private static Task<DealsResponse> LogAsync(ApiClient client, object deal) =>
        client.PostAsync("/api/deals", deal).ContinueWith(task => ReadAsync(task.Result, HttpStatusCode.Created)).Unwrap();

    private static async Task<DealsResponse> GetAsync(ApiClient client, Setup setup, string month = "2026-12") =>
        await ReadAsync(await client.GetAsync($"/api/deals?teamId={setup.TeamId}&month={month}"));

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, string message)
    {
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(message);
    }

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

    [Fact, Trait("AC", "REQ-DEAL-001 AC-1"), Trait("AC", "REQ-DEAL-001 AC-3")]
    public async Task A_deal_counts_toward_the_pod_of_whose_deal_it_is_with_net_as_gross_times_share()
    {
        using var setup = await SetUpAsync();

        var screen = await LogAsync(setup.Admin, Deal(setup.People["Priya"]));

        var deal = screen.Deals.Single();
        deal.Should().Match<DealResponse>(row =>
            row.PodName == "Pod A" && row.ClosedByName == "Priya" && row.Type == DealType.Intake && row.TypeLabel == "Intake"
            && row.Gross == 50_000m && row.SharePercent == 50m && row.Net == 25_000m && row.CanChange);
        screen.Pods.Single(pod => pod.PodName == "Pod A").Should().Match<PodDealsResponse>(pod =>
            pod.NetBrokerage == 25_000m && pod.DealsRented == 1 && pod.Target == 490_000m);
        screen.Pods.Single(pod => pod.PodName == "Pod B").NetBrokerage.Should().Be(0m);
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-1")]
    public async Task Another_pods_deal_counts_toward_that_pod()
    {
        using var setup = await SetUpAsync();

        var screen = await LogAsync(setup.Admin, Deal(setup.People["Vikram"], DealType.DirectPortfolio, 20_000m));

        screen.Pods.Single(pod => pod.PodName == "Pod B").NetBrokerage.Should().Be(20_000m, "a Direct deal keeps 100%");
        screen.Pods.Single(pod => pod.PodName == "Pod A").NetBrokerage.Should().Be(0m);
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-2")]
    public async Task Only_someone_in_a_pod_who_can_close_deals_can_be_whose_deal()
    {
        using var setup = await SetUpAsync();

        var coordinator = await setup.Admin.PostAsync("/api/deals", Deal(setup.People["Sana"]));
        var seniorManager = await setup.Admin.PostAsync("/api/deals", Deal(setup.People["Meera"]));
        var nobody = await setup.Admin.PostAsync("/api/deals", Deal(Guid.NewGuid()));
        var form = (await GetAsync(setup.Admin, setup)).Form!;

        await ShouldBeRefusedAsync(coordinator, "Choose whose deal this is");
        await ShouldBeRefusedAsync(seniorManager, "Choose whose deal this is");
        await ShouldBeRefusedAsync(nobody, "Choose whose deal this is");
        form.Closers.Select(person => person.Name).Should().Equal("Priya", "Rahul", "Vikram");
        form.Coordinators.Select(person => person.Name).Should().Equal("Sana");
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-2")]
    public async Task A_sales_coordinator_who_can_close_deals_can_be_whose_deal()
    {
        using var setup = await SetUpAsync();
        var closingCoordinator = await AddAsync(setup.Admin, "Asha", Line(setup.TeamId, setup.PodB, Position.SalesCoordinator, 18_000m, canCloseDeals: true));

        var screen = await LogAsync(setup.Admin, Deal(closingCoordinator, coordinator: setup.People["Sana"]));

        screen.Deals.Single().Should().Match<DealResponse>(deal => deal.PodName == "Pod B" && deal.CoordinatorName == "Sana");
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-3")]
    public async Task A_service_deal_has_no_brokerage_and_still_counts_as_rented()
    {
        using var setup = await SetUpAsync();

        var withBrokerage = await setup.Admin.PostAsync("/api/deals", Deal(setup.People["Rahul"], DealType.Service, 1_000m));
        await LogAsync(setup.Admin, Deal(setup.People["Rahul"], DealType.Intake, 50_000m));
        var screen = await LogAsync(setup.Admin, Deal(setup.People["Rahul"], DealType.Service, 0m));

        await ShouldBeRefusedAsync(withBrokerage, "A Service deal has no brokerage");
        screen.Deals.Should().Contain(deal => deal.Type == DealType.Service && deal.Net == 0m && deal.SharePercent == 0m);
        screen.Totals.Should().Be(new DealTotalsResponse(25_000m, 2, 12_500m));
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-3")]
    public async Task The_share_can_be_changed_from_the_types_default()
    {
        using var setup = await SetUpAsync();

        var screen = await LogAsync(setup.Admin, Deal(setup.People["Rahul"], DealType.Release, 36_000m, share: 40m));
        var tooMuch = await setup.Admin.PostAsync("/api/deals", Deal(setup.People["Rahul"], share: 120m));

        screen.Deals.Single().Should().Match<DealResponse>(deal => deal.SharePercent == 40m && deal.Net == 14_400m);
        await ShouldBeRefusedAsync(tooMuch, "0 to 100%");
    }

    [Theory, Trait("AC", "REQ-DEAL-001 AC-4")]
    [InlineData("2026-12-16")]
    [InlineData("2026-11-30")]
    [InlineData("2027-01-02")]
    public async Task A_deal_is_logged_for_this_month_up_to_today(string date)
    {
        using var setup = await SetUpAsync();

        var response = await setup.Admin.PostAsync("/api/deals", Deal(setup.People["Rahul"], date: date));

        await ShouldBeRefusedAsync(response, DealEndpoints.DateMessage);
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-4")]
    public async Task A_past_months_deals_are_shown_but_fixed()
    {
        using var setup = await SetUpAsync();
        Guid dealId;
        await using (var connection = await database.OpenSuperuserConnectionAsync())
        {
            dealId = await Sql.ScalarAsync<Guid>(
                connection,
                """
                insert into deals (tenant_id, id, team_id, pod_id, closed_by_member_id, deal_date, property, type, gross, share_percent, net)
                  values (@tenant, gen_random_uuid(), @team, @pod, @member, date '2026-11-20', 'Flat 9', 'Intake', 40000, 50, 20000)
                returning id
                """,
                ("tenant", setup.Company.TenantId),
                ("team", setup.TeamId),
                ("pod", setup.PodA),
                ("member", setup.People["Rahul"]));
        }

        var november = await GetAsync(setup.Admin, setup, "2026-11");
        var change = await setup.Admin.PutAsync($"/api/deals/{dealId}", Deal(setup.People["Rahul"]));
        var remove = await setup.Admin.DeleteAsync($"/api/deals/{dealId}");

        november.Should().Match<DealsResponse>(screen => !screen.Editable && screen.Form == null && screen.Totals.NetBrokerage == 20_000m);
        november.Deals.Single().CanChange.Should().BeFalse();
        await ShouldBeRefusedAsync(change, DealEndpoints.PastMonthMessage);
        await ShouldBeRefusedAsync(remove, DealEndpoints.PastMonthMessage);
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-5")]
    public async Task The_page_shows_net_brokerage_deals_rented_and_average_net_per_deal()
    {
        using var setup = await SetUpAsync();

        await LogAsync(setup.Admin, Deal(setup.People["Rahul"], DealType.DirectPortfolio, 19_000m));
        await LogAsync(setup.Admin, Deal(setup.People["Priya"], DealType.Intake, 78_000m));
        var screen = await LogAsync(setup.Admin, Deal(setup.People["Vikram"], DealType.Release, 36_000m));

        screen.Totals.Should().Be(new DealTotalsResponse(76_000m, 3, 25_333.33m));
        screen.Form!.Types.Should().HaveCount(5);
        screen.Form.FirstDay.Should().Be("2026-12-01");
        screen.Form.Today.Should().Be("2026-12-15");
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-6")]
    public async Task Changing_and_removing_a_deal_are_audited_and_a_removed_deal_leaves_every_total()
    {
        using var setup = await SetUpAsync();
        var logged = await LogAsync(setup.Admin, Deal(setup.People["Rahul"], DealType.Intake, 50_000m));
        var dealId = logged.Deals.Single().Id;

        var changed = await ReadAsync(await setup.Admin.PutAsync($"/api/deals/{dealId}", Deal(setup.People["Vikram"], DealType.Intake, 60_000m)));
        var removed = await ReadAsync(await setup.Admin.DeleteAsync($"/api/deals/{dealId}"));

        changed.Deals.Single().Should().Match<DealResponse>(deal => deal.PodName == "Pod B" && deal.Net == 30_000m);
        removed.Deals.Should().BeEmpty();
        removed.Totals.Should().Be(new DealTotalsResponse(0m, 0, null));
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var actions = await Sql.ScalarAsync<string[]>(
            connection,
            """
            select array_agg(action || ':' || coalesce(((before->>'net')::numeric)::bigint::text, '-') || '>' || coalesce(((after->>'net')::numeric)::bigint::text, '-'))
            from audit_log where tenant_id = @tenant and entity_type = 'deal'
            """,
            ("tenant", setup.Company.TenantId));
        actions.Should().BeEquivalentTo("deal.logged:->25000", "deal.changed:25000>30000", "deal.removed:30000>-");
    }

    [Fact, Trait("AC", "REQ-DEAL-001 AC-7")]
    public async Task The_financial_year_locks_once_a_deal_exists_even_if_it_is_removed()
    {
        using var setup = await SetUpAsync();
        await using var context = TestCompany.SuperuserContext(database, setup.Company.TenantId);
        var financialYearLock = new FinancialYearLock(context);

        var before = await financialYearLock.IsLockedAsync(CancellationToken.None);
        var logged = await LogAsync(setup.Admin, Deal(setup.People["Rahul"]));
        await setup.Admin.DeleteAsync($"/api/deals/{logged.Deals.Single().Id}");
        var after = await financialYearLock.IsLockedAsync(CancellationToken.None);

        before.Should().BeFalse();
        after.Should().BeTrue();
    }

    [Theory, Trait("AC", "REQ-DEAL-001 AC-8")]
    [InlineData("", "Intake", "Enter the property")]
    [InlineData("Flat 2", null, "Choose the type of deal")]
    public async Task Missing_details_are_explained(string property, string? type, string message)
    {
        using var setup = await SetUpAsync();

        var response = await setup.Admin.PostAsync("/api/deals", new
        {
            dealDate = "2026-12-10",
            property,
            type,
            gross = 1_000m,
            closedByMemberId = setup.People["Rahul"],
        });

        await ShouldBeRefusedAsync(response, message);
    }

    [Fact]
    public async Task A_sales_coordinator_sees_and_logs_their_own_pods_deals_only()
    {
        using var setup = await SetUpAsync();
        await LogAsync(setup.Admin, Deal(setup.People["Vikram"], DealType.DirectPortfolio, 20_000m));
        using var coordinator = await SignedInMemberAsync(setup, "SC", Line(setup.TeamId, setup.PodA, Position.SalesCoordinator, 18_000m));

        var screen = await LogAsync(coordinator, Deal(setup.People["Priya"]));
        var otherPod = await coordinator.PostAsync("/api/deals", Deal(setup.People["Vikram"]));

        screen.Pods.Select(pod => pod.PodName).Should().Equal("Pod A");
        screen.Deals.Should().ContainSingle().Which.ClosedByName.Should().Be("Priya");
        screen.Form!.Closers.Select(person => person.Name).Should().Equal("Priya", "Rahul");
        otherPod.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Another_companys_deal_is_not_found_and_signed_out_callers_get_401()
    {
        using var other = await SetUpAsync();
        using var setup = await SetUpAsync();
        using var signedOut = _api.CreateApiClient();
        var theirs = (await LogAsync(other.Admin, Deal(other.People["Rahul"]))).Deals.Single().Id;

        var change = await setup.Admin.PutAsync($"/api/deals/{theirs}", Deal(setup.People["Rahul"]));
        var read = await setup.Admin.GetAsync($"/api/deals?teamId={other.TeamId}");
        var anonymous = await signedOut.GetAsync("/api/deals");

        change.StatusCode.Should().Be(HttpStatusCode.NotFound);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}