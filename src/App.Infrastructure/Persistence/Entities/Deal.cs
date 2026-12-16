using App.Domain.Deals;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One deal (REQ-DEAL-001): whose deal it is, the pod it counts toward that month, and its brokerage. Net brokerage is
/// worked out by the API (gross × share) and stored, so totals are a plain sum. Removed softly.
/// </summary>
public sealed class Deal : TenantBusinessRecord
{
    public Guid TeamId { get; set; }

    /// <summary>The pod of <see cref="ClosedByMemberId"/> in the deal's month.</summary>
    public Guid PodId { get; set; }

    /// <summary>Whose deal it is.</summary>
    public Guid ClosedByMemberId { get; set; }

    public Guid? CoordinatorMemberId { get; set; }

    /// <summary>The deal-done date; it sets the month the deal counts in.</summary>
    public DateOnly DealDate { get; set; }

    public string Property { get; set; } = "";

    public string? Renter { get; set; }

    public DealType Type { get; set; }

    public decimal Gross { get; set; }

    public decimal SharePercent { get; set; }

    public decimal Net { get; set; }
}