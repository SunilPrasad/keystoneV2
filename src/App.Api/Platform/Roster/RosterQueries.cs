using App.Domain.Common;
using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

namespace App.Api.Platform.Roster;

/// <summary>
/// Roster lines by month, in the database (REQ-SETUP-003). The same rule as <see cref="RosterPeriod.Covers"/>, written
/// so EF Core can translate it; a test checks the two agree. Use these instead of writing the month check by hand.
/// </summary>
public static class RosterQueries
{
    /// <summary>Lines that apply in <paramref name="month"/>: where each person sits that month.</summary>
    public static IQueryable<RosterLine> ActiveIn(this IQueryable<RosterLine> lines, MonthKey month)
    {
        var firstDay = month.FirstDay;
        return lines.Where(line => line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay));
    }

    /// <summary>Lines that apply in any month from <paramref name="first"/> to <paramref name="last"/>.</summary>
    public static IQueryable<RosterLine> ActiveDuring(this IQueryable<RosterLine> lines, MonthKey first, MonthKey last)
    {
        var (firstDay, lastDay) = (first.FirstDay, last.FirstDay);
        return lines.Where(line => line.FromMonth <= lastDay && (line.UntilMonth == null || line.UntilMonth >= firstDay));
    }

    /// <summary>Lines that apply in <paramref name="month"/> or start later: everything not already over.</summary>
    public static IQueryable<RosterLine> NotEndedBefore(this IQueryable<RosterLine> lines, MonthKey month)
    {
        var firstDay = month.FirstDay;
        return lines.Where(line => line.UntilMonth == null || line.UntilMonth >= firstDay);
    }

    /// <summary>The line's months as the domain sees them, for checks in memory.</summary>
    public static RosterPeriod Period(Guid id, DateOnly fromMonth, DateOnly? untilMonth) =>
        new(id, MonthKey.FromFirstDay(fromMonth), untilMonth is { } until ? MonthKey.FromFirstDay(until) : null);
}