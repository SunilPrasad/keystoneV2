using App.Domain.Common;

namespace App.Domain.Settings;

/// <summary>
/// Which weekly off day applies in a month (REQ-SETUP-001 AC-7). Each change applies from its month on, so earlier
/// months keep the day they had.
/// </summary>
public static class WeeklyOffSchedule
{
    /// <summary>The day in force in <paramref name="month"/>, or null when there is none (no change at or before it).</summary>
    public static DayOfWeek? DayFor(MonthKey month, IEnumerable<WeeklyOffChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);

        WeeklyOffChange? latest = null;
        foreach (var change in changes)
        {
            if (change.FromMonth <= month && (latest is null || change.FromMonth > latest.Value.FromMonth))
            {
                latest = change;
            }
        }

        return latest?.Day;
    }
}