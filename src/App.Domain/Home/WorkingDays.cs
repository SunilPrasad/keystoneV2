using App.Domain.Common;

namespace App.Domain.Home;

/// <summary>REQ-HOME-001 AC-4: a month's working days are its days other than the team's weekly off day.</summary>
public static class WorkingDays
{
    /// <summary>The working days in <paramref name="month"/>. With no weekly off, every day.</summary>
    public static int InMonth(MonthKey month, DayOfWeek? weeklyOff) => UpTo(month, month.LastDay, weeklyOff);

    /// <summary>
    /// The working days from the 1st of <paramref name="month"/> up to and including <paramref name="day"/>, so
    /// "working day 13 of 26" counts today. A day after the month counts the whole month; one before it, none.
    /// </summary>
    public static int UpTo(MonthKey month, DateOnly day, DayOfWeek? weeklyOff)
    {
        var last = day > month.LastDay ? month.LastDay : day;
        var count = 0;
        for (var date = month.FirstDay; date <= last; date = date.AddDays(1))
        {
            if (date.DayOfWeek != weeklyOff)
            {
                count++;
            }
        }

        return count;
    }
}