using App.Api.Platform.Audit;
using App.Api.Platform.Authentication;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Security;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

/// <summary>The services every Members endpoint uses, with the per-request answers loaded once.</summary>
internal sealed class MemberRequest(
    KeystoneDbContext database,
    MemberPermissions permissions,
    RequestTenantContext tenant,
    CompanyCalendarService calendar,
    AuditLog audit,
    MemberLogins logins,
    SignInService signIn)
{
    private MemberAccess? _access;
    private MonthKey? _month;

    public KeystoneDbContext Database => database;

    public AuditLog Audit => audit;

    /// <summary>REQ-SETUP-005: each member's login status, read once per request.</summary>
    public Task<IReadOnlyDictionary<Guid, MemberLogin>> LoginsAsync(CancellationToken cancellationToken) =>
        logins.ForCompanyAsync(cancellationToken);

    /// <summary>REQ-SETUP-005 AC-1: may the viewer send invitations and use the Active switch?</summary>
    public async Task<bool> CanManageLoginsAsync(CancellationToken cancellationToken) =>
        await permissions.ScopeOfAsync(PermissionCodes.InvitationsManage, cancellationToken) is not null;

    /// <summary>REQ-SETUP-005 AC-8: one email belongs to one company.</summary>
    public Task<bool> EmailUsedElsewhereAsync(string email, CancellationToken cancellationToken) =>
        signIn.EmailUsedElsewhereAsync(email, cancellationToken);

    /// <summary>REQ-SETUP-005 AC-5: pending invitations of this member stop working. The caller saves.</summary>
    public async Task CancelInvitationsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var pending = await database.Invitations
            .Where(invitation => invitation.MemberId == memberId && invitation.Status == InvitationStatus.Pending)
            .ToListAsync(cancellationToken);
        foreach (var invitation in pending)
        {
            invitation.Status = InvitationStatus.Cancelled;
        }

        await signIn.RemoveInvitationLinksAsync([.. pending.Select(invitation => invitation.Id)], cancellationToken);
    }

    public static MemberSignIn SignInFor(bool isActive, DateTimeOffset? lastSignInAt, MemberLogin? login) =>
        new(isActive, login?.Status ?? LoginStatus.NotInvited, lastSignInAt, login?.InvitationExpiresAt);

    public async Task<MonthKey> MonthAsync(CancellationToken cancellationToken) =>
        _month ??= (await calendar.GetAsync(cancellationToken)).CurrentMonth;

    public async Task<MemberAccess> AccessAsync(CancellationToken cancellationToken) =>
        _access ??= await MemberAccess.LoadAsync(database, permissions, tenant, await MonthAsync(cancellationToken), cancellationToken);

    public async Task<Placement> PlacementAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var firstDay = (await MonthAsync(cancellationToken)).FirstDay;
        var line = await database.Roster.AsNoTracking()
            .Where(row => row.MemberId == memberId && row.FromMonth <= firstDay && (row.UntilMonth == null || row.UntilMonth >= firstDay))
            .Select(row => new { row.TeamId, row.PodId })
            .FirstOrDefaultAsync(cancellationToken);
        return new Placement(memberId, line?.TeamId, line?.PodId);
    }

    /// <summary>The member, if they exist and the viewer may see them; another company's member is simply not found.</summary>
    public async Task<(Member? Member, IResult? Problem)> FindVisibleAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == memberId, cancellationToken);
        if (member is null || !(await AccessAsync(cancellationToken)).CanView(await PlacementAsync(memberId, cancellationToken)))
        {
            return (null, ProblemResponses.NotFound(MemberEndpoints.NotFoundMessage));
        }

        return (member, null);
    }

    /// <summary>The member, if the viewer may manage them. AC-2: nobody changes their own line or weekly off day.</summary>
    public async Task<(Member? Member, IResult? Problem)> FindManagedAsync(Guid memberId, CancellationToken cancellationToken, bool ownChangeRefused = false)
    {
        var (member, problem) = await FindVisibleAsync(memberId, cancellationToken);
        if (problem is not null)
        {
            return (null, problem);
        }

        var access = await AccessAsync(cancellationToken);
        if (ownChangeRefused && member!.Id == access.Viewer.MemberId)
        {
            return (null, ProblemResponses.Forbidden(MemberEndpoints.OwnLineMessage));
        }

        if (!access.CanManage(await PlacementAsync(memberId, cancellationToken)))
        {
            return (null, ProblemResponses.Forbidden(MemberEndpoints.ManageDeniedMessage));
        }

        return (member, null);
    }
}