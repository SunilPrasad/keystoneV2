namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// The sign-in directory's entry for one invitation link (REQ-SETUP-005, decided on #13): the link's hash to its
/// company, so accepting it works before anyone is signed in. Platform table like <see cref="Login"/>: holds no names
/// or company data, and only the sign-in service reads it, one hash at a time. The invitation itself stays in the
/// company's own <see cref="Invitation"/> row.
/// </summary>
public sealed class InvitationLink
{
    /// <summary>SHA-256 of the secret link, hex encoded. The link itself is never stored.</summary>
    public required string TokenHash { get; set; }

    public Guid TenantId { get; set; }

    public Guid InvitationId { get; set; }

    /// <summary>The invited member: accepting acts as them, so the audit log names them.</summary>
    public Guid MemberId { get; set; }

    /// <summary>The invited email trimmed and in lower case: AC-8, one email belongs to one company.</summary>
    public required string NormalizedEmail { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}