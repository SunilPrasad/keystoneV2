using App.Api.Platform.Authentication;
using App.Api.Platform.Permissions;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Invitations;

/// <summary>
/// REQ-SETUP-005 Invite and sign in: routes and messages. Sending, resending and cancelling live in
/// InvitationEndpoints.Send, the Active switch in InvitationEndpoints.Active, and the anonymous accept page in
/// InvitationEndpoints.Accept. Sending and the switch need "Manage logins" (AC-1).
/// </summary>
public static partial class InvitationEndpoints
{
    public const string DeniedMessage = "You don't have permission to send invitations.";
    public const string NotFoundMessage = "This member doesn't exist or was removed.";
    public const string EmailElsewhereMessage = "This email is already used in another Keystone account.";
    public const string NotSentMessage = "The invitation email couldn't be sent. Check the email settings and try again.";
    public const string LinkMessage = "This invitation link has expired or was already used. Ask your admin for a new one.";
    public const string OwnAccessMessage = "You can't make yourself inactive.";
    public const string LastAdminMessage = "The last active Admin can't be made inactive.";

    public static void MapInvitationEndpoints(this IEndpointRouteBuilder app)
    {
        var member = app.MapGroup("/api/members/{memberId:guid}").RequirePermission(PermissionCodes.InvitationsManage, DeniedMessage);
        member.MapPost("/invitation", SendAsync);
        member.MapDelete("/invitation", CancelAsync);
        member.MapPut("/active", SetActiveAsync);

        // REQ-SETUP-005: the accept page is opened from the email, before anyone is signed in.
        app.MapGet("/api/invitations/{token}", OpenAsync).AllowAnonymous();
        app.MapPost("/api/invitations/{token}/accept", AcceptAsync).AllowAnonymous();
    }

    public static string AlreadyJoinedMessage(string name) => $"{name} has already joined.";

    public static string LeftMessage(string name) => $"{name} has been removed from the company.";

    public static string InactiveMessage(string name) => $"{name} is inactive. Make them active before inviting them.";

    public static string NothingToCancelMessage(string name) => $"{name} has no invitation to cancel.";

    public static string PasswordMessage(int length) => $"Choose a password of at least {length} characters.";

    private static async Task<MemberAccessResponse> AccessAsync(Member member, MemberLogins logins, CancellationToken cancellationToken)
    {
        var login = await logins.ForMemberAsync(member.Id, cancellationToken);
        return new MemberAccessResponse(member.Id, login.Status, member.IsActive, member.LastLoginAt, login.InvitationExpiresAt);
    }

    private static Task<List<Invitation>> PendingAsync(KeystoneDbContext database, Guid memberId, CancellationToken cancellationToken) =>
        database.Invitations
            .Where(invitation => invitation.MemberId == memberId && invitation.Status == App.Domain.Organisation.InvitationStatus.Pending)
            .ToListAsync(cancellationToken);
}