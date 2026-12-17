using App.Domain.Organisation;

namespace App.Api.Features.Invitations;

/// <summary>
/// A member's sign-in access after a change (REQ-SETUP-005): login status, the Active switch, the last sign-in and,
/// while a link is pending, when it expires.
/// </summary>
public sealed record MemberAccessResponse(
    Guid MemberId, LoginStatus Status, bool IsActive, DateTimeOffset? LastSignInAt, DateTimeOffset? InvitationExpiresAt);

public sealed record ActiveRequest(bool Active);

/// <summary>What the accept page shows before the person chooses a password. The email can't be changed (AC-4).</summary>
public sealed record InvitationResponse(string Name, string Email, string CompanyName, int MinimumPasswordLength);

public sealed record AcceptInvitationRequest(string? Password);