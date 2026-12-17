using App.Domain.Common;
using App.Domain.Settings;

namespace App.Domain.Organisation;

/// <summary>What a person's weekly off change says (REQ-SETUP-003): follow their team, their own day, or none.</summary>
public enum MemberWeeklyOffChoice
{
    TeamDefault,
    Day,
    None,
}

public readonly record struct MemberWeeklyOffChange(MonthKey FromMonth, MemberWeeklyOffChoice Choice, DayOfWeek? Day);

public static class MemberWeeklyOffSchedule
{
    public static MemberWeeklyOffChange? ChangeFor(MonthKey month, IEnumerable<MemberWeeklyOffChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        MemberWeeklyOffChange? latest = null;
        foreach (var change in changes)
        {
            if (change.FromMonth <= month && (latest is null || change.FromMonth > latest.Value.FromMonth))
            {
                latest = change;
            }
        }

        return latest;
    }

    /// <summary>The person's day in a month; <paramref name="teamDay"/> is their team's day that month (null = none).</summary>
    public static DayOfWeek? DayFor(MonthKey month, IEnumerable<MemberWeeklyOffChange> changes, DayOfWeek? teamDay)
    {
        var change = ChangeFor(month, changes);
        return change?.Choice switch
        {
            MemberWeeklyOffChoice.Day => change.Value.Day,
            MemberWeeklyOffChoice.None => null,
            _ => teamDay,
        };
    }

    /// <summary>
    /// The person's day in a month, where "follow my team" means their team's day, or the company's day when they are
    /// in no team that month (<paramref name="teamChanges"/> null).
    /// </summary>
    public static DayOfWeek? DayFor(
        MonthKey month,
        IEnumerable<MemberWeeklyOffChange> changes,
        IEnumerable<TeamWeeklyOffChange>? teamChanges,
        IEnumerable<WeeklyOffChange> companyChanges) =>
        DayFor(month, changes, TeamWeeklyOffSchedule.DayForTeamOrCompany(month, teamChanges, companyChanges));
}