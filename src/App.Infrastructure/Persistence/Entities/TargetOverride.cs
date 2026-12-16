namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A typed target for one month (REQ-PLAN-001 AC-3, AC-4) that replaces the computed one: for a pod, or for the whole
/// team when <see cref="PodId"/> is null. Clearing the override deletes the row; the audit log keeps the history.
/// </summary>
public sealed class TargetOverride : TenantOwnedEntity
{
    public Guid Id { get; set; }

    public Guid TeamId { get; set; }

    public Guid? PodId { get; set; }

    /// <summary>The first day of the month.</summary>
    public DateOnly Month { get; set; }

    public decimal Amount { get; set; }
}