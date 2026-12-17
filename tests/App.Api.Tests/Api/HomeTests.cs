using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Home;
using App.Api.Tests.Database;
using App.Domain.Deals;
using App.Domain.Home;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>
/// REQ-HOME-001 Team Home: brokerage against target. The test clock is Tuesday 15-Dec-2026, financial year
/// April–March, and from December Rentals takes Tuesday off, so December has 26 working days and the 15th is working day 12.
/// The team's target is ₹7,00,000 a month from December (Pod A ₹4,90,000 + Pod B ₹2,10,000) and ₹0 before.
/// </summary>
[Collection(DatabaseCollection.Name)]
public sealed class HomeTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    /// <summary>
    /// December so far: Direct-Portfolio ₹1,00,000, Intake ₹50,000 at 50%, Release ₹36,000 at 50% and a Service deal,
    /// so ₹1,43,000 net from 4 deals. Earlier: August ₹60,000, October ₹70,000, November ₹62,000, one deal each.
    /// </summary>
    private async Task<RentalsTeam> SetUpWithDealsAsync()
    {
        var setup = await RentalsTeam.SetUpAsync(database, _api);
        var weeklyOff = await setup.Admin.PutAsync(
            $"/api/teams/{setup.TeamId}/weekly-off", new { choice = TeamWeeklyOffChoice.Day, day = DayOfWeek.Tuesday, fromMonth = "2026-12" });
        weeklyOff.StatusCode.Should().Be(HttpStatusCode.OK, await weeklyOff.Content.ReadAsStringAsync());

        await LogAsync(setup, "Vikram", DealType.DirectPortfolio, 100_000m);
        await LogAsync(setup, "Priya", DealType.Intake, 50_000m);
        await LogAsync(setup, "Rahul", DealType.Release, 36_000m);
        await LogAsync(setup, "Rahul", DealType.Service, 0m);
        await setup.InsertPastDealAsync(database, "2026-08-12", DealType.Intake, 120_000m, 60_000m);
        await setup.InsertPastDealAsync(database, "2026-10-03", DealType.Intake, 140_000m, 70_000m);
        await setup.InsertPastDealAsync(database, "2026-11-28", DealType.Intake, 124_000m, 62_000m);
        return setup;
    }

    private static async Task<Guid> LogAsync(RentalsTeam setup, string closer, DealType type, decimal gross)
    {
        var response = await setup.Admin.PostAsync("/api/deals", new
        {
            dealDate = "2026-12-10",
            property = "Flat 1",
            type,
            gross,
            closedByMemberId = setup.People[closer],
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<Features.Deals.DealsResponse>(ApiClient.Json);
        return body!.Deals[0].Id;
    }

    private static async Task<HomeResponse> HomeAsync(ApiClient client, string query = "")
    {
        var response = await client.GetAsync($"/api/home{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<HomeResponse>(ApiClient.Json))!;
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-1"), Trait("AC", "REQ-HOME-001 AC-4")]
    public async Task The_till_date_card_compares_done_with_the_pace_target()
    {
        using var setup = await SetUpWithDealsAsync();

        var home = await HomeAsync(setup.Admin);

        home.Month.Should().Be("2026-12");
        home.Brokerage!.FinancialYear.Should().Be("FY 2026-27");
        home.Brokerage.TillDate.Should().Be(new TillDateResponse(
            MonthTarget: 700_000m,
            WorkingDaysDone: 12,
            WorkingDaysInMonth: 26,
            WeeklyOff: DayOfWeek.Tuesday,
            PaceTarget: 323_076.92m,
            MtdDone: 143_000m,
            MtdPercentOfPace: 44,
            MtdPending: -180_076.92m,
            YtdTarget: 323_076.92m,
            ClosedFrom: "2026-04",
            ClosedThrough: "2026-11",
            YtdDone: 335_000m,
            YtdPercent: 104,
            YtdPending: 11_923.08m));
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-2"), Trait("AC", "REQ-HOME-001 AC-3"), Trait("AC", "REQ-HOME-001 AC-5"), Trait("AC", "REQ-HOME-001 AC-6")]
    public async Task The_tiles_show_the_zone_what_is_still_needed_and_the_run_rates()
    {
        using var setup = await SetUpWithDealsAsync();

        var tiles = (await HomeAsync(setup.Admin)).Brokerage!.Tiles;

        tiles.Should().Be(new BrokerageTilesResponse(
            MonthNet: 143_000m,
            MonthPercentOfTarget: 20,
            Zone: BrokerageZone.Poor,
            StillNeeded: 557_000m,
            DealsNeeded: 28,
            PlanningNetPerDeal: 20_000m,
            WorkingDaysLeft: 14,
            ClosedNet: 192_000m,
            ClosedTarget: 0m,
            ClosedVariance: 192_000m,
            YearTarget: 2_800_000m,
            MonthsLeft: 4,
            RequiredRunRate: 652_000m,
            CurrentRunRate: 64_000m,
            RequiredAboveCurrent: true,
            Landing: 448_000m));
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-2"), Trait("AC", "REQ-HOME-001 AC-7")]
    public async Task Each_month_shows_target_threshold_and_net_with_running_totals()
    {
        using var setup = await SetUpWithDealsAsync();

        var brokerage = (await HomeAsync(setup.Admin)).Brokerage!;

        brokerage.Months.Select(month => month.Month).Should().Equal(
            "2026-04", "2026-05", "2026-06", "2026-07", "2026-08", "2026-09", "2026-10", "2026-11", "2026-12", "2027-01", "2027-02", "2027-03");
        brokerage.Months[4].Should().Match<BrokerageMonthResponse>(august =>
            august.Target == 0m && august.Net == 60_000m && august.Rented == 1 && august.Zone == null && august.Percent == null);
        brokerage.Months[8].Should().Be(new BrokerageMonthResponse(
            "2026-12", 100_000m, 700_000m, 500_000m, 1_000_000m, 143_000m, -557_000m, 20, 4, BrokerageZone.Poor,
            700_000m, 500_000m, 1_000_000m, 335_000m));
        brokerage.Months[9].Should().Match<BrokerageMonthResponse>(january =>
            january.Net == null && january.Zone == null && january.CumulativeNet == null && january.CumulativeTarget == 1_400_000m);
        brokerage.Total.Should().Be(new BrokerageTotalResponse(400_000m, 2_800_000m, 335_000m, -2_465_000m, 12, 7));
    }

    [Fact]
    public async Task The_deal_mix_shows_this_months_deals_by_type_and_the_release_margin()
    {
        using var setup = await SetUpWithDealsAsync();

        var mix = (await HomeAsync(setup.Admin)).Brokerage!.DealMix;

        mix.Types.Should().Equal(
            new DealMixRow(DealType.DirectPortfolio, "Direct-Portfolio", 1, 100_000m, 100_000m),
            new DealMixRow(DealType.Intake, "Intake", 1, 25_000m, 25_000m),
            new DealMixRow(DealType.Release, "Release", 1, 18_000m, 18_000m),
            new DealMixRow(DealType.Service, "Service", 1, 0m, 0m));
        mix.All.Should().Be(new DealMixRow(null, "All", 4, 143_000m, 35_750m));
        mix.ReleaseDeals.Should().Be(1);
        mix.ReleaseMarginGivenAway.Should().Be(18_000m);
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-1")]
    public async Task A_removed_deal_does_not_count()
    {
        using var setup = await RentalsTeam.SetUpAsync(database, _api);
        var dealId = await LogAsync(setup, "Vikram", DealType.DirectPortfolio, 100_000m);
        await LogAsync(setup, "Priya", DealType.Intake, 50_000m);

        (await setup.Admin.DeleteAsync($"/api/deals/{dealId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        var brokerage = (await HomeAsync(setup.Admin)).Brokerage!;

        brokerage.Tiles.MonthNet.Should().Be(25_000m);
        brokerage.DealMix.All.Deals.Should().Be(1);
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-5")]
    public async Task Deals_needed_follow_the_teams_planning_net_per_deal()
    {
        using var setup = await SetUpWithDealsAsync();

        var invalid = await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings",
            new { fromMonth = "2026-12", targetMultiple = 7m, buildingFrom = 5m, excellentFrom = 10m, planningNetPerDeal = 0m });
        var changed = await setup.Admin.PutAsync(
            $"/api/targets/teams/{setup.TeamId}/settings",
            new { fromMonth = "2026-12", targetMultiple = 7m, buildingFrom = 5m, excellentFrom = 10m, planningNetPerDeal = 25_000m });
        var tiles = (await HomeAsync(setup.Admin)).Brokerage!.Tiles;

        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await invalid.Content.ReadAsStringAsync()).Should().Contain("planning net per deal");
        changed.StatusCode.Should().Be(HttpStatusCode.OK, await changed.Content.ReadAsStringAsync());
        tiles.PlanningNetPerDeal.Should().Be(25_000m);
        tiles.DealsNeeded.Should().Be(23, "₹5,57,000 ÷ ₹25,000 = 22.28, rounded up");
    }

    [Fact]
    public async Task A_past_reporting_month_is_complete_and_later_months_are_not_reported()
    {
        using var setup = await SetUpWithDealsAsync();

        var november = (await HomeAsync(setup.Admin, "?month=2026-11")).Brokerage!;
        var future = await setup.Admin.GetAsync("/api/home?month=2027-01");

        november.TillDate.Should().Match<TillDateResponse>(card =>
            card.WorkingDaysDone == card.WorkingDaysInMonth && card.MtdDone == 62_000m && card.ClosedThrough == "2026-10");
        november.Tiles.CurrentRunRate.Should().Be(65_000m, "the average of August and October");
        november.Months.Single(month => month.Month == "2026-12").Net.Should().BeNull();
        future.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-8")]
    public async Task A_senior_manager_sees_their_team_with_pod_pay_and_an_asm_sees_no_team()
    {
        using var setup = await RentalsTeam.SetUpAsync(database, _api);
        using var senior = await setup.SignedInMemberAsync(database, _api, "Senior Manager", RentalsTeam.Line(setup.TeamId, null, Position.SeniorManager, 1_00_000m));
        using var asm = await setup.SignedInMemberAsync(database, _api, "ASM", RentalsTeam.Line(setup.TeamId, setup.PodB, Position.Manager, 40_000m));

        var seniorHome = await HomeAsync(senior);
        var asmHome = await HomeAsync(asm);
        var asmTeam = await asm.GetAsync($"/api/home?teamId={setup.TeamId}");

        seniorHome.TeamId.Should().Be(setup.TeamId);
        seniorHome.Brokerage!.Months.Single(month => month.Month == "2026-12").PodPay.Should().Be(140_000m);
        asmHome.Teams.Should().BeEmpty();
        asmHome.Brokerage.Should().BeNull();
        asmTeam.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-8")]
    public async Task Another_companys_team_is_not_found_and_signed_out_callers_get_401()
    {
        using var other = await RentalsTeam.SetUpAsync(database, _api);
        using var setup = await RentalsTeam.SetUpAsync(database, _api);
        using var signedOut = _api.CreateApiClient();

        var read = await setup.Admin.GetAsync($"/api/home?teamId={other.TeamId}");
        var anonymous = await signedOut.GetAsync("/api/home");

        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}