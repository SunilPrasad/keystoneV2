using App.Domain.Common;
using App.Domain.Settings;

namespace App.Domain.Organisation;

/// <summary>What a team's weekly off change says (REQ-SETUP-002 AC-4).</summary>
public enum TeamWeeklyOffChoice
{
    /// <summary>Follow the company's default weekly off day, whatever it is in that month.</summary>
    CompanyDefault,

    /// <summary>The team's own day.</summary>
    Day,

    /// <summary>The team has no weekly off day.</summary>
    None,
}

/// <summary>From <see cref="FromMonth"/> on, the team follows <see cref="Choice"/>; <see cref="Day"/> is set only for <see cref="TeamWeeklyOffChoice.Day"/>.</summary>
public readonly record struct TeamWeeklyOffChange(MonthKey FromMonth, TeamWeeklyOffChoice Choice, DayOfWeek? Day);

/// <summary>Which weekly off day a team has in a month: its own latest change, or the company's day.</summary>
public static class TeamWeeklyOffSchedule
{
    /// <summary>The team's change in force in <paramref name="month"/>, or null when it has none (it follows the company).</summary>
    public static TeamWeeklyOffChange? ChangeFor(MonthKey month, IEnumerable<TeamWeeklyOffChange> teamChanges)
    {
        ArgumentNullException.ThrowIfNull(teamChanges);

        TeamWeeklyOffChange? latest = null;
        foreach (var change in teamChanges)
        {
            if (change.FromMonth <= month && (latest is null || change.FromMonth > latest.Value.FromMonth))
            {
                latest = change;
            }
        }

        return latest;
    }

    /// <summary>The team's weekly off day in <paramref name="month"/>; null means none.</summary>
    public static DayOfWeek? DayFor(
        MonthKey month, IEnumerable<TeamWeeklyOffChange> teamChanges, IEnumerable<WeeklyOffChange> companyChanges)
    {
        var change = ChangeFor(month, teamChanges);
        return change?.Choice switch
        {
            TeamWeeklyOffChoice.Day => change.Value.Day,
            TeamWeeklyOffChoice.None => null,
            _ => WeeklyOffSchedule.DayFor(month, companyChanges),
        };
    }

    /// <summary>A person's team day in a month; someone in no team that month (<paramref name="teamChanges"/> null) gets the company day.</summary>
    public static DayOfWeek? DayForTeamOrCompany(
        MonthKey month, IEnumerable<TeamWeeklyOffChange>? teamChanges, IEnumerable<WeeklyOffChange> companyChanges) =>
        teamChanges is null ? WeeklyOffSchedule.DayFor(month, companyChanges) : DayFor(month, teamChanges, companyChanges);
}