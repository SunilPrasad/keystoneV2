namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A person in the company. One row per person, never duplicated. Team, pod and fixed pay are not here: they change
/// by month and live in the roster (<see cref="RosterLine"/>).
/// </summary>
public sealed class Member : TenantBusinessRecord
{
    public required string Name { get; set; }

    /// <summary>Required (REQ-SETUP-003); unique in the company ignoring capitals.</summary>
    public required string Email { get; set; }

    public DateTimeOffset? LastLoginAt { get; set; }

    public DateOnly JoinedDate { get; set; }

    public DateOnly? LeftDate { get; set; }

    /// <summary>REQ-SETUP-005 AC-6 and AC-7: only active members can sign in. Separate from the roster.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>REQ-SETUP-008 AC-3: at most one, from the company's list, with no history. A label only.</summary>
    public Guid? DesignationId { get; set; }
}