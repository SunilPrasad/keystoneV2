using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>One roster line: a member's team, pod, position and fixed pay from one month until another (or onwards).</summary>
public sealed class RosterLine : TenantBusinessRecord
{
    public Guid MemberId { get; set; }

    public Guid TeamId { get; set; }

    /// <summary>Empty only for a Senior Manager, who sits over all pods.</summary>
    public Guid? PodId { get; set; }

    public Position Position { get; set; }

    public decimal FixedPay { get; set; }

    /// <summary>Counted in Pod Pay (REQ-SETUP-003 AC-7). Pre-filled on for the ASM and SEs.</summary>
    public bool InPodPay { get; set; }

    /// <summary>May be recorded as closing a deal. Pre-filled on for the ASM and SEs.</summary>
    public bool CanCloseDeals { get; set; }

    /// <summary>First month the line applies, stored as the 1st of the month.</summary>
    public DateOnly FromMonth { get; set; }

    /// <summary>Last month the line applies (inclusive), stored as the 1st of the month; empty means onwards.</summary>
    public DateOnly? UntilMonth { get; set; }
}