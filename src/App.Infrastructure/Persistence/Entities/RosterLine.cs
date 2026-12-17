namespace App.Infrastructure.Persistence.Entities;

/// <summary>One roster line: a member's team, pod and fixed pay from one month until another (or onwards).</summary>
public sealed class RosterLine : TenantBusinessRecord
{
    public Guid MemberId { get; set; }

    public Guid TeamId { get; set; }

    /// <summary>Optional for everyone (REQ-SETUP-008 AC-6): empty means not in a pod.</summary>
    public Guid? PodId { get; set; }

    public decimal FixedPay { get; set; }

    /// <summary>Counted in Pod Pay (REQ-SETUP-003 AC-7). Starts off; only ever on for someone in a pod (REQ-SETUP-008 AC-6).</summary>
    public bool InPodPay { get; set; }

    /// <summary>First month the line applies, stored as the 1st of the month.</summary>
    public DateOnly FromMonth { get; set; }

    /// <summary>Last month the line applies (inclusive), stored as the 1st of the month; empty means onwards.</summary>
    public DateOnly? UntilMonth { get; set; }
}