using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One change of a team's weekly off day (REQ-SETUP-002 AC-4): from <see cref="FromMonth"/> on, the team follows
/// <see cref="Choice"/>. <see cref="DayOfWeek"/> is set only when the choice is a day.
/// </summary>
public sealed class TeamWeeklyOff : TenantOwnedEntity
{
    public Guid TeamId { get; set; }

    /// <summary>The first day of the month the change applies from.</summary>
    public DateOnly FromMonth { get; set; }

    public TeamWeeklyOffChoice Choice { get; set; }

    public DayOfWeek? DayOfWeek { get; set; }
}