using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class PositionRulesTests
{
    [Theory, Trait("AC", "AC-2.3")]
    [InlineData(Position.SeniorManager, false)]
    [InlineData(Position.Manager, true)]
    [InlineData(Position.SalesExecutive, true)]
    [InlineData(Position.SalesCoordinator, true)]
    public void Only_a_senior_manager_sits_outside_a_pod(Position position, bool requiresPod) =>
        PositionRules.RequiresPod(position).Should().Be(requiresPod);

    [Theory]
    [InlineData(Position.SeniorManager, false)]
    [InlineData(Position.Manager, true)]
    [InlineData(Position.SalesExecutive, true)]
    [InlineData(Position.SalesCoordinator, false)]
    public void Pod_pay_counts_the_manager_and_sales_executives_only(Position position, bool counts) =>
        PositionRules.InPodPayByDefault(position).Should().Be(counts);
}