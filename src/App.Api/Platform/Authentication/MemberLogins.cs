using App.Domain.Organisation;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Authentication;

/// <summary>Where one member stands with signing in (REQ-SETUP-005): status, and when a pending link expires.</summary>
public sealed record MemberLogin(LoginStatus Status, DateTimeOffset? InvitationExpiresAt);

/// <summary>
/// Reads login status for the members screens and the invitation endpoints. Two queries whatever the number of
/// members: who has a login (through the sign-in service) and each member's latest invitation.
/// </summary>
public sealed class MemberLogins(KeystoneDbContext database, SignInService signIn, TimeProvider timeProvider)
{
    public async Task<IReadOnlyDictionary<Guid, MemberLogin>> ForCompanyAsync(CancellationToken cancellationToken)
    {
        var withLogin = await signIn.MembersWithLoginAsync(cancellationToken);
        var latest = await database.Invitations.AsNoTracking()
            .GroupBy(invitation => invitation.MemberId)
            // The pending one if there is one (at most one per email), else the newest.
            .Select(group => group
                .OrderByDescending(invitation => invitation.Status == InvitationStatus.Pending)
                .ThenByDescending(invitation => invitation.CreatedAt)
                .Select(invitation => new { invitation.MemberId, invitation.Status, invitation.ExpiresAt })
                .First())
            .ToListAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var memberIds = await database.Members.AsNoTracking().Select(member => member.Id).ToListAsync(cancellationToken);
        var byMember = latest.ToDictionary(row => row.MemberId);

        return memberIds.ToDictionary(
            id => id,
            id =>
            {
                var invitation = byMember.GetValueOrDefault(id);
                var status = InvitationRules.StatusFor(withLogin.Contains(id), invitation?.Status, invitation?.ExpiresAt, now);
                return new MemberLogin(status, status is LoginStatus.Invited or LoginStatus.Expired ? invitation!.ExpiresAt : null);
            });
    }

    public async Task<MemberLogin> ForMemberAsync(Guid memberId, CancellationToken cancellationToken) =>
        (await ForCompanyAsync(cancellationToken)).GetValueOrDefault(memberId) ?? new MemberLogin(LoginStatus.NotInvited, null);
}