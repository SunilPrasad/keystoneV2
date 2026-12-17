using App.Api.Platform.Audit;
using App.Api.Platform.Authentication;
using App.Api.Platform.Errors;
using App.Api.Platform.Tenancy;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Invitations;

// REQ-SETUP-005 AC-7: the Active switch.
public static partial class InvitationEndpoints
{
    /// <summary>
    /// Making a member inactive ends their sessions and pending links at once; making them active again restores
    /// access. Nobody switches themselves off, and the last active Admin stays active.
    /// </summary>
    private static async Task<IResult> SetActiveAsync(
        Guid memberId,
        ActiveRequest request,
        KeystoneDbContext database,
        SignInService signIn,
        MemberLogins logins,
        RequestTenantContext tenant,
        AuditLog audit,
        CancellationToken cancellationToken)
    {
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == memberId, cancellationToken);
        if (member is null)
        {
            return ProblemResponses.NotFound(NotFoundMessage);
        }

        if (member.IsActive == request.Active)
        {
            return Results.Ok(await AccessAsync(member, logins, cancellationToken));
        }

        if (!request.Active)
        {
            if (member.Id == tenant.Required.MemberId)
            {
                return ProblemResponses.Forbidden(OwnAccessMessage);
            }

            var activeAdmins = await database.RoleMembers
                .Join(database.Roles.Where(role => role.IsAdmin), link => link.RoleId, role => role.Id, (link, _) => link.MemberId)
                .Join(database.Members.Where(row => row.IsActive), id => id, row => row.Id, (id, _) => id)
                .ToListAsync(cancellationToken);
            if (AccessRules.LeavesNoActiveAdmin(activeAdmins, member.Id))
            {
                return ProblemResponses.Conflict(LastAdminMessage);
            }

            await signIn.EndSessionsAsync(member.Id, cancellationToken);
            var pending = await PendingAsync(database, member.Id, cancellationToken);
            foreach (var invitation in pending)
            {
                invitation.Status = App.Domain.Organisation.InvitationStatus.Cancelled;
            }

            await signIn.RemoveInvitationLinksAsync([.. pending.Select(invitation => invitation.Id)], cancellationToken);
        }

        member.IsActive = request.Active;
        audit.Add(request.Active ? "member.activated" : "member.deactivated", "member", member.Id, null, new { member.Email });
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await AccessAsync(member, logins, cancellationToken));
    }
}