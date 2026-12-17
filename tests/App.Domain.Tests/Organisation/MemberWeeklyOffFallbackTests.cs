using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

/// <summary>REQ-SETUP-003: a person who follows their team gets the team's day, or the company's when in no team.</summary>
public sealed class MemberWeeklyOffFallbackTests
{
    private static readonly MonthKey December = MonthKey.Parse("2026-12");
    private static readonly WeeklyOffChange[] CompanyTuesday = [new(MonthKey.Parse("2026-04"), DayOfWeek.Tuesday)];
    private static readonly TeamWeeklyOffChange[] TeamSunday = [new(MonthKey.Parse("2026-04"), TeamWeeklyOffChoice.Day, DayOfWeek.Sunday)];

    [Fact, Trait("AC", "REQ-SETUP-003")]
    public void Someone_in_a_team_who_follows_it_gets_the_team_day()
    {
        MemberWeeklyOffSchedule.DayFor(December, [], TeamSunday, CompanyTuesday).Should().Be(DayOfWeek.Sunday);
    }

    [Fact, Trait("AC", "REQ-SETUP-003")]
    public void Someone_in_no_team_this_month_gets_the_company_day()
    {
        MemberWeeklyOffSchedule.DayFor(December, [], null, CompanyTuesday).Should().Be(DayOfWeek.Tuesday);
    }

    [Fact, Trait("AC", "REQ-SETUP-003")]
    public void Their_own_day_wins_over_the_team_and_the_company()
    {
        MemberWeeklyOffChange[] own = [new(MonthKey.Parse("2026-10"), MemberWeeklyOffChoice.Day, DayOfWeek.Friday)];

        MemberWeeklyOffSchedule.DayFor(December, own, TeamSunday, CompanyTuesday).Should().Be(DayOfWeek.Friday);
        MemberWeeklyOffSchedule.DayFor(December, own, null, CompanyTuesday).Should().Be(DayOfWeek.Friday);
    }
}