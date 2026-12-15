using App.Domain.Common;

using FluentAssertions;

namespace App.Domain.Tests.Common;

public sealed class MonthKeyTests
{
    [Fact, Trait("AC", "AC-2.4")]
    public void Month_is_stored_as_its_first_day()
    {
        var month = MonthKey.From(new DateOnly(2026, 11, 17));

        month.FirstDay.Should().Be(new DateOnly(2026, 11, 1));
        month.LastDay.Should().Be(new DateOnly(2026, 11, 30));
        month.ToString().Should().Be("2026-11");
    }

    [Fact, Trait("AC", "AC-2.4")]
    public void Reading_a_stored_month_refuses_a_day_other_than_the_first()
    {
        var act = () => MonthKey.FromFirstDay(new DateOnly(2026, 11, 15));

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("2026-12", 1, "2027-01")]
    [InlineData("2026-04", -1, "2026-03")]
    [InlineData("2026-02", 12, "2027-02")]
    public void Adding_months_crosses_year_ends(string start, int months, string expected) =>
        MonthKey.Parse(start).AddMonths(months).Should().Be(MonthKey.Parse(expected));

    [Fact]
    public void Months_compare_in_calendar_order()
    {
        var october = MonthKey.Parse("2026-10");
        var november = MonthKey.Parse("2026-11");

        (october < november).Should().BeTrue();
        (november >= october).Should().BeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void A_month_outside_1_to_12_is_refused(int month)
    {
        var act = () => new MonthKey(2026, month);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}