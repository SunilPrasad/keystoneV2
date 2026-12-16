using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class PodPayTests
{
    [Fact, Trait("AC", "REQ-SETUP-003 AC-7")]
    public void Pod_pay_is_the_fixed_pay_of_the_lines_counted_in_pod_pay()
    {
        PodPayLine[] pod =
        [
            new(Position.Manager, 45_000m, InPodPay: true),
            new(Position.SalesExecutive, 25_000m, InPodPay: true),
            new(Position.SalesCoordinator, 18_000m, InPodPay: false),
        ];

        PodPay.For(pod).Should().Be(70_000m);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-8")]
    public void Someone_counted_with_no_fixed_pay_adds_nothing()
    {
        PodPay.AddsNothing(new PodPayLine(Position.SalesExecutive, 0m, InPodPay: true)).Should().BeTrue();
        PodPay.AddsNothing(new PodPayLine(Position.SalesCoordinator, 0m, InPodPay: false)).Should().BeFalse();
    }

    [Theory, Trait("AC", "REQ-SETUP-003 AC-3")]
    [InlineData("0", true)]
    [InlineData("45000.50", true)]
    [InlineData("45000.505", false)]
    [InlineData("-1", false)]
    public void Fixed_pay_is_zero_or_more_to_the_paisa(string amount, bool valid)
    {
        PodPay.IsValidFixedPay(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);
    }

    [Theory]
    [InlineData(Position.Manager, true)]
    [InlineData(Position.SalesExecutive, true)]
    [InlineData(Position.SalesCoordinator, false)]
    [InlineData(Position.SeniorManager, false)]
    public void The_ticks_are_pre_filled_on_for_the_asm_and_ses(Position position, bool on)
    {
        PositionRules.InPodPayByDefault(position).Should().Be(on);
        PositionRules.CanCloseDealsByDefault(position).Should().Be(on);
    }
}