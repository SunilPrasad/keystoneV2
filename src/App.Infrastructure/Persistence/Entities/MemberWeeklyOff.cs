using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One change of a person's weekly off day (REQ-SETUP-003): from <see cref="FromMonth"/> on, they follow
/// <see cref="Choice"/>. <see cref="DayOfWeek"/> is set only when the choice is a day.
/// </summary>
public sealed class MemberWeeklyOff : TenantOwnedEntity
{
    public Guid MemberId { get; set; }

    public DateOnly FromMonth { get; set; }

    public MemberWeeklyOffChoice Choice { get; set; }

    public DayOfWeek? DayOfWeek { get; set; }
}