using App.Domain.Common;
using App.Domain.Plan;

using FluentAssertions;

namespace App.Domain.Tests.Plan;

public sealed class PodTargetTests
{
    private static readonly TargetSettings Defaults = TargetSettings.Default;

    [Theory, Trait("AC", "REQ-PLAN-001 AC-1")]
    [InlineData("45350", "317450")]
    [InlineData("70000", "490000")]
    [InlineData("0", "0")]
    [InlineData("45000.55", "315003.85")]
    public void The_computed_target_is_the_multiple_times_pod_pay_exactly(string podPay, string target)
    {
        PodTarget.Computed(decimal.Parse(podPay, System.Globalization.CultureInfo.InvariantCulture), Defaults)
            .Should().Be(decimal.Parse(target, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-3")]
    public void An_override_replaces_the_computed_target()
    {
        PodTarget.Used(315_000m, 350_000m).Should().Be(350_000m);
        PodTarget.Used(315_000m, null).Should().Be(315_000m);
        PodTarget.Used(315_000m, 0m).Should().Be(0m, "₹0 is a valid override");
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-4")]
    public void The_team_target_is_the_sum_of_pod_targets_unless_overridden()
    {
        PodTarget.TeamUsed([490_000m, 350_000m], null).Should().Be(840_000m);
        PodTarget.TeamUsed([490_000m, 350_000m], 900_000m).Should().Be(900_000m);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-7")]
    public void Zones_start_at_5x_7x_and_10x_pod_pay_by_default()
    {
        // Pod Pay 70,000 → target 4,90,000.
        PodTarget.Zones(490_000m, Defaults).Should().Be(new TargetZones(350_000m, 490_000m, 700_000m));
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-7")]
    public void With_an_override_the_zones_move_so_the_target_zone_starts_at_the_target()
    {
        PodTarget.Zones(350_000m, Defaults).Should().Be(new TargetZones(250_000m, 350_000m, 500_000m));
    }

    [Theory, Trait("AC", "REQ-PLAN-001 AC-6")]
    [InlineData("7", "5", "10", true)]
    [InlineData("8", "6", "12.5", true)]
    [InlineData("7", "7", "10", false)]
    [InlineData("7", "5", "7", false)]
    [InlineData("0", "0", "10", false)]
    [InlineData("7", "5", "10.555", false)]
    public void Zone_limits_must_rise(string multiple, string building, string excellent, bool valid)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        PodTarget.IsValid(new TargetSettings(decimal.Parse(multiple, culture), decimal.Parse(building, culture), decimal.Parse(excellent, culture), 20_000m))
            .Should().Be(valid);
    }

    [Fact, Trait("AC", "REQ-PLAN-001 AC-6")]
    public void Settings_follow_the_latest_change_from_that_month_or_before()
    {
        var changes = new[]
        {
            new TargetSettingsChange(MonthKey.Parse("2027-02"), new TargetSettings(8m, 6m, 11m, 20_000m)),
            new TargetSettingsChange(MonthKey.Parse("2027-05"), new TargetSettings(9m, 6m, 12m, 25_000m)),
        };

        PodTarget.SettingsFor(MonthKey.Parse("2027-01"), changes).Should().Be(Defaults);
        PodTarget.SettingsFor(MonthKey.Parse("2027-03"), changes).Multiple.Should().Be(8m);
        PodTarget.SettingsFor(MonthKey.Parse("2027-07"), changes).Multiple.Should().Be(9m);
    }

    [Theory, Trait("AC", "REQ-PLAN-001 AC-3")]
    [InlineData("0", true)]
    [InlineData("350000.50", true)]
    [InlineData("-1", false)]
    [InlineData("10.555", false)]
    public void An_override_is_zero_or_more_to_the_paisa(string amount, bool valid)
    {
        PodTarget.IsValidAmount(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);
    }
}