using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

/// <summary>REQ-SETUP-002 AC-4 worked examples: the company is on Tuesday throughout unless a test says otherwise.</summary>
public sealed class TeamWeeklyOffScheduleTests
{
    private static readonly WeeklyOffChange[] CompanyTuesday = [new(MonthKey.Parse("2026-04"), DayOfWeek.Tuesday)];

    private static TeamWeeklyOffChange Change(string month, TeamWeeklyOffChoice choice, DayOfWeek? day = null) =>
        new(MonthKey.Parse(month), choice, day);

    private static DayOfWeek? DayFor(string month, params TeamWeeklyOffChange[] team) =>
        TeamWeeklyOffSchedule.DayFor(MonthKey.Parse(month), team, CompanyTuesday);

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public void A_team_without_its_own_day_uses_the_company_day()
    {
        DayFor("2026-12").Should().Be(DayOfWeek.Tuesday);
    }

    [Theory, Trait("AC", "REQ-SETUP-002 AC-4")]
    [InlineData("2026-12", DayOfWeek.Tuesday)]
    [InlineData("2027-01", DayOfWeek.Sunday)]
    [InlineData("2027-06", DayOfWeek.Sunday)]
    public void The_team_day_applies_from_its_month_and_earlier_months_keep_the_old_day(string month, DayOfWeek expected)
    {
        DayFor(month, Change("2027-01", TeamWeeklyOffChoice.Day, DayOfWeek.Sunday)).Should().Be(expected);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public void A_team_can_go_back_to_the_company_default_from_a_later_month()
    {
        var sunday = Change("2027-01", TeamWeeklyOffChoice.Day, DayOfWeek.Sunday);
        var backToDefault = Change("2027-04", TeamWeeklyOffChoice.CompanyDefault);

        DayFor("2027-03", sunday, backToDefault).Should().Be(DayOfWeek.Sunday);
        DayFor("2027-04", sunday, backToDefault).Should().Be(DayOfWeek.Tuesday);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public void A_team_can_have_no_weekly_off_day()
    {
        DayFor("2027-03", Change("2027-02", TeamWeeklyOffChoice.None)).Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-4")]
    public void A_team_on_the_company_default_follows_a_later_company_change()
    {
        WeeklyOffChange[] company = [.. CompanyTuesday, new(MonthKey.Parse("2027-03"), DayOfWeek.Monday)];

        TeamWeeklyOffSchedule.DayFor(MonthKey.Parse("2027-03"), [], company).Should().Be(DayOfWeek.Monday);
    }
}