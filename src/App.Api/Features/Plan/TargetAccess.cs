using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

/// <summary>
/// What the signed-in member may see and set on Plan › Pod targets (REQ-PLAN-001 AC-9, AC-10), judged against where
/// they sit this month. Seeing a pod's target follows "View members"; Pod Pay follows "View fixed pay"; changing a
/// target follows "Set targets". The team target and settings need a scope that covers the whole team.
/// </summary>
internal sealed class TargetAccess
{
    private readonly Placement _viewer;
    private readonly PermissionScope? _view;
    private readonly PermissionScope? _pay;
    private readonly PermissionScope? _set;

    private TargetAccess(Placement viewer, PermissionScope? view, PermissionScope? pay, PermissionScope? set)
    {
        _viewer = viewer;
        _view = view;
        _pay = pay;
        _set = set;
    }

    public static async Task<TargetAccess> LoadAsync(
        KeystoneDbContext database,
        MemberPermissions permissions,
        RequestTenantContext tenant,
        MonthKey currentMonth,
        CancellationToken cancellationToken)
    {
        var memberId = tenant.Required.MemberId;
        var firstDay = currentMonth.FirstDay;
        var line = await database.Roster.AsNoTracking()
            .Where(row => row.MemberId == memberId && row.FromMonth <= firstDay && (row.UntilMonth == null || row.UntilMonth >= firstDay))
            .Select(row => new { row.TeamId, row.PodId })
            .FirstOrDefaultAsync(cancellationToken);

        return new TargetAccess(
            new Placement(memberId, line?.TeamId, line?.PodId),
            await permissions.ScopeOfAsync(PermissionCodes.MembersView, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.SalariesView, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.TargetsSet, cancellationToken));
    }

    public bool CanViewPod(Guid teamId, Guid podId) => Covers(_view, Pod(teamId, podId)) || Covers(_set, Pod(teamId, podId));

    public bool CanViewTeam(Guid teamId) => Covers(_view, Team(teamId)) || Covers(_set, Team(teamId));

    public bool CanViewPodPay(Guid teamId, Guid podId) => Covers(_pay, Pod(teamId, podId));

    public bool CanSetPod(Guid teamId, Guid podId) => Covers(_set, Pod(teamId, podId));

    public bool CanSetTeam(Guid teamId) => Covers(_set, Team(teamId));

    private static Placement Pod(Guid teamId, Guid podId) => new(Guid.Empty, teamId, podId);

    private static Placement Team(Guid teamId) => new(Guid.Empty, teamId, null);

    private bool Covers(PermissionScope? scope, Placement target) =>
        scope is { } granted && ScopeRules.Covers(granted, _viewer, target);
}