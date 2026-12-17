namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One change of a team's target settings (REQ-PLAN-001 AC-6), as multiples of Pod Pay, in force from
/// <see cref="FromMonth"/> until the next change. A team with no rows uses the defaults.
/// </summary>
public sealed class TeamTargetSettings : TenantOwnedEntity
{
    public Guid TeamId { get; set; }

    /// <summary>The first day of the month the change applies from.</summary>
    public DateOnly FromMonth { get; set; }

    public decimal TargetMultiple { get; set; }

    public decimal BuildingFrom { get; set; }

    public decimal ExcellentFrom { get; set; }

    /// <summary>REQ-HOME-001 AC-5: the net brokerage a deal is planned at, in rupees.</summary>
    public decimal PlanningNetPerDeal { get; set; }
}