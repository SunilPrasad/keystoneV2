namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One change of the company's default weekly off day (REQ-SETUP-001 AC-7): from <see cref="FromMonth"/> on, the
/// day is <see cref="DayOfWeek"/> (null = none). Earlier months keep the day of the change before.
/// </summary>
public sealed class CompanyWeeklyOff : TenantOwnedEntity
{
    /// <summary>The first day of the month the change applies from.</summary>
    public DateOnly FromMonth { get; set; }

    public DayOfWeek? DayOfWeek { get; set; }
}