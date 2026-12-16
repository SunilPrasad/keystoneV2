using App.Domain.Common;
using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Settings;

public sealed class WeeklyOffScheduleTests
{
    private static readonly WeeklyOffChange[] TuesdayThenSunday =
    [
        new(MonthKey.Parse("2026-04"), DayOfWeek.Tuesday),
        new(MonthKey.Parse("2027-01"), DayOfWeek.Sunday),
    ];

    [Theory, Trait("AC", "REQ-SETUP-001 AC-7")]
    [InlineData("2026-12", DayOfWeek.Tuesday)]
    [InlineData("2027-01", DayOfWeek.Sunday)]
    [InlineData("2027-06", DayOfWeek.Sunday)]
    [InlineData("2026-04", DayOfWeek.Tuesday)]
    public void Each_change_applies_from_its_month_and_earlier_months_keep_the_old_day(string month, DayOfWeek expected)
    {
        WeeklyOffSchedule.DayFor(MonthKey.Parse(month), TuesdayThenSunday).Should().Be(expected);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-7")]
    public void Before_the_first_change_there_is_no_weekly_off_day()
    {
        WeeklyOffSchedule.DayFor(MonthKey.Parse("2026-03"), TuesdayThenSunday).Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-7")]
    public void A_change_to_none_means_no_weekly_off_day_from_that_month()
    {
        WeeklyOffChange[] changes = [.. TuesdayThenSunday, new(MonthKey.Parse("2027-03"), null)];

        WeeklyOffSchedule.DayFor(MonthKey.Parse("2027-02"), changes).Should().Be(DayOfWeek.Sunday);
        WeeklyOffSchedule.DayFor(MonthKey.Parse("2027-03"), changes).Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-6")]
    public void A_new_company_starts_with_tuesday()
    {
        CompanyDefaults.WeeklyOffDay.Should().Be(DayOfWeek.Tuesday);
    }
}