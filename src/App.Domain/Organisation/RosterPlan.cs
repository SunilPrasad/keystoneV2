using App.Domain.Common;

namespace App.Domain.Organisation;

/// <summary>A roster line's months: from the 1st of <see cref="From"/> to the end of <see cref="Until"/> (null = onwards).</summary>
public readonly record struct RosterPeriod(Guid Id, MonthKey From, MonthKey? Until)
{
    public bool Covers(MonthKey month) => From <= month && (Until is null || month <= Until.Value);
}

/// <summary>What to do to a person's roster lines: end some, drop some, and (for a change) start one.</summary>
public sealed record RosterPlanResult(IReadOnlyList<(Guid Id, MonthKey Until)> End, IReadOnlyList<Guid> Drop);

/// <summary>
/// How a "change from month" and a leaving date reshape a person's roster lines (REQ-SETUP-003 AC-4, AC-5, AC-9).
/// Lines never overlap: a change applies from its month on, so the line before ends the month before, and lines
/// that start in or after that month are replaced.
/// </summary>
public static class RosterPlan
{
    public static RosterPlanResult ChangeFrom(MonthKey from, IEnumerable<RosterPeriod> lines) => Cut(lines, from.AddMonths(-1));

    /// <summary>The person works until the end of <paramref name="lastMonth"/>; nothing of theirs runs past it.</summary>
    public static RosterPlanResult Leave(MonthKey lastMonth, IEnumerable<RosterPeriod> lines) => Cut(lines, lastMonth);

    private static RosterPlanResult Cut(IEnumerable<RosterPeriod> lines, MonthKey lastKeptMonth)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var end = new List<(Guid, MonthKey)>();
        var drop = new List<Guid>();
        foreach (var line in lines)
        {
            if (line.From > lastKeptMonth)
            {
                drop.Add(line.Id);
            }
            else if (line.Until is null || line.Until.Value > lastKeptMonth)
            {
                end.Add((line.Id, lastKeptMonth));
            }
        }

        return new RosterPlanResult(end, drop);
    }
}