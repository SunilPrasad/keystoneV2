using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

/// <summary>The services every Members endpoint uses, with the per-request answers loaded once.</summary>
internal sealed class MemberRequest(
    KeystoneDbContext database, MemberPermissions permissions, RequestTenantContext tenant, CompanyCalendarService calendar, AuditLog audit)
{
    private MemberAccess? _access;
    private MonthKey? _month;

    public KeystoneDbContext Database => database;

    public AuditLog Audit => audit;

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