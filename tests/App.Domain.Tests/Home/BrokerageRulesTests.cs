using App.Domain.Common;
using App.Domain.Home;
using App.Domain.Plan;

using FluentAssertions;

namespace App.Domain.Tests.Home;

public sealed class BrokerageRulesTests
{
    private static readonly MonthKey December = MonthKey.Parse("2026-12");

    [Fact, Trait("AC", "REQ-HOME-001 AC-4")]
    public void December_2026_has_26_working_days_with_Tuesday_off()
    {
        WorkingDays.InMonth(December, DayOfWeek.Tuesday).Should().Be(26);
        WorkingDays.InMonth(December, null).Should().Be(31);
    }

    [Theory, Trait("AC", "REQ-HOME-001 AC-4")]
    [InlineData("2026-12-16", 13)]
    [InlineData("2026-12-15", 12)]
    [InlineData("2026-12-01", 0)]
    [InlineData("2026-12-02", 1)]
    [InlineData("2027-01-05", 26)]
    [InlineData("2026-11-30", 0)]
    public void Working_days_done_count_today(string today, int expected) =>
        WorkingDays.UpTo(December, DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture), DayOfWeek.Tuesday)
            .Should().Be(expected);

    [Fact]
    public void The_pace_target_spreads_the_month_over_its_working_days()
    {
        BrokerageRules.PaceTarget(245_000m, 13, 26).Should().Be(122_500m);
        BrokerageRules.PaceTarget(100_000m, 1, 3).Should().Be(33_333.33m);
        BrokerageRules.PaceTarget(100_000m, 0, 0).Should().Be(100_000m);
    }

    [Theory, Trait("AC", "REQ-HOME-001 AC-2"), Trait("AC", "REQ-HOME-001 AC-3")]
    [InlineData(174_999.99, BrokerageZone.Poor)]
    [InlineData(175_000, BrokerageZone.Building)]
    [InlineData(245_000, BrokerageZone.Target)]
    [InlineData(349_999, BrokerageZone.Target)]
    [InlineData(350_000, BrokerageZone.Excellent)]
    public void The_zone_follows_threshold_target_and_excellent(decimal net, BrokerageZone expected)
    {
        // Target ₹2,45,000 at the defaults: threshold 5/7 → ₹1,75,000, excellent 10/7 → ₹3,50,000.
        var zones = PodTarget.Zones(245_000m, TargetSettings.Default);

        BrokerageRules.Zone(net, zones).Should().Be(expected);
    }

    [Theory, Trait("AC", "REQ-HOME-001 AC-5")]
    [InlineData(113_000, 20_000, 6)]
    [InlineData(120_000, 20_000, 6)]
    [InlineData(120_001, 20_000, 7)]
    [InlineData(0, 20_000, 0)]
    public void Deals_needed_round_up(decimal stillNeeded, decimal planningNet, int expected) =>
        BrokerageRules.DealsNeeded(stillNeeded, planningNet).Should().Be(expected);

    [Fact]
    public void Still_needed_never_goes_below_zero()
    {
        BrokerageRules.StillNeeded(245_000m, 132_000m).Should().Be(113_000m);
        BrokerageRules.StillNeeded(245_000m, 300_000m).Should().Be(0m);
    }

    [Fact, Trait("AC", "REQ-HOME-001 AC-6")]
    public void The_current_run_rate_averages_the_last_three_finished_months_with_deals()
    {
        var months = new[]
        {
            new MonthBrokerage(MonthKey.Parse("2026-07"), 10_000m, 1),
            new MonthBrokerage(MonthKey.Parse("2026-08"), 60_000m, 3),
            new MonthBrokerage(MonthKey.Parse("2026-09"), 0m, 0),
            new MonthBrokerage(MonthKey.Parse("2026-10"), 70_000m, 4),
            new MonthBrokerage(MonthKey.Parse("2026-11"), 62_000m, 3),
        };

        BrokerageRules.CurrentRunRate(months).Should().Be(64_000m);
        BrokerageRules.CurrentRunRate([]).Should().BeNull();
    }

    [Fact]
    public void Required_run_rate_and_landing_cover_the_months_left()
    {
        BrokerageRules.RequiredRunRate(1_975_000m, 417_000m, 4).Should().Be(389_500m);
        BrokerageRules.RequiredRunRate(1_000_000m, 1_200_000m, 4).Should().Be(0m);
        BrokerageRules.Landing(417_000m, 64_000m, 4).Should().Be(673_000m);
        BrokerageRules.Landing(417_000m, null, 4).Should().BeNull();
    }

    [Fact]
    public void Percentages_are_whole_numbers_and_need_a_target()
    {
        BrokerageRules.Percent(134_000m, 122_500m).Should().Be(109);
        BrokerageRules.Percent(1m, 0m).Should().BeNull();
    }
}