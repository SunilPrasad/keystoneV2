namespace App.Domain.Organisation;

/// <summary>Where a member stands with signing in, as the members list shows it (REQ-SETUP-005).</summary>
public enum LoginStatus
{
    NotInvited,
    Invited,
    Expired,
    Joined,
}

/// <summary>REQ-SETUP-005: invitations. Pure rules; the API supplies the clock and the stored values.</summary>
public static class InvitationRules
{
    /// <summary>AC-2: the company setting for how long a link lasts is 1 to 30 days.</summary>
    public const int MinimumExpiryDays = 1;
    public const int MaximumExpiryDays = 30;

    public static bool IsValidExpiryDays(int days) => days is >= MinimumExpiryDays and <= MaximumExpiryDays;

    /// <summary>AC-2: a link sent now expires this many days later.</summary>
    public static DateTimeOffset ExpiresAt(DateTimeOffset sentAt, int days) => sentAt.AddDays(days);

    /// <summary>AC-2 and AC-5: a link works only while its invitation is pending and not yet expired.</summary>
    public static bool IsUsable(InvitationStatus status, DateTimeOffset expiresAt, DateTimeOffset now) =>
        status == InvitationStatus.Pending && now < expiresAt;

    /// <summary>
    /// A member who has a login has joined, whatever their invitations say (the first Admin never had one).
    /// Otherwise their latest invitation decides: pending is Invited until it expires; cancelled or none is Not invited.
    /// </summary>
    public static LoginStatus StatusFor(bool hasLogin, InvitationStatus? latest, DateTimeOffset? expiresAt, DateTimeOffset now) =>
        hasLogin ? LoginStatus.Joined
        : latest == InvitationStatus.Pending && expiresAt is { } expiry
            ? (now < expiry ? LoginStatus.Invited : LoginStatus.Expired)
        : latest == InvitationStatus.Accepted ? LoginStatus.Joined
        : LoginStatus.NotInvited;
}