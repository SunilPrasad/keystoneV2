using App.Domain.Common;
using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Settings;

public sealed class FinancialYearTests
{
    [Theory, Trait("AC", "REQ-SETUP-001 AC-3")]
    [InlineData(4, "2026-12-15", "FY 2026-27", "2026-04", "2027-03")]
    [InlineData(1, "2026-12-15", "FY 2026", "2026-01", "2026-12")]
    [InlineData(4, "2027-03-31", "FY 2026-27", "2026-04", "2027-03")]
    [InlineData(4, "2027-04-01", "FY 2027-28", "2027-04", "2028-03")]
    [InlineData(10, "2026-12-15", "FY 2026-27", "2026-10", "2027-09")]
    [InlineData(4, "2099-06-01", "FY 2099-00", "2099-04", "2100-03")]
    public void Follows_the_start_month(int startMonth, string date, string label, string first, string last)
    {
        var year = FinancialYear.For(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), startMonth);

        year.Label.Should().Be(label);
        year.FirstMonth.Should().Be(MonthKey.Parse(first));
        year.LastMonth.Should().Be(MonthKey.Parse(last));
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-3")]
    public void Contains_exactly_its_twelve_months()
    {
        var year = FinancialYear.For(new DateOnly(2026, 12, 15), 4);

        year.Contains(MonthKey.Parse("2026-04")).Should().BeTrue();
        year.Contains(MonthKey.Parse("2027-03")).Should().BeTrue();
        year.Contains(MonthKey.Parse("2026-03")).Should().BeFalse();
        year.Contains(MonthKey.Parse("2027-04")).Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Refuses_a_start_month_outside_one_to_twelve(int startMonth)
    {
        var act = () => FinancialYear.For(new DateOnly(2026, 12, 15), startMonth);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}