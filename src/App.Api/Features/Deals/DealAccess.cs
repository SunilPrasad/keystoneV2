using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

namespace App.Api.Features.Deals;

/// <summary>
/// Which deals the signed-in member may see, log and change (REQ-SETUP-004 AC-9, AC-10). Each follows its own
/// permission, judged against the person whose deal it is and where they sit this month: Own covers only your own
/// deals, Pod your pod's, Team your team's.
/// </summary>
internal sealed class DealAccess
{
    private readonly Placement _viewer;
    private readonly PermissionScope? _view;
    private readonly PermissionScope? _close;
    private readonly PermissionScope? _edit;

    private DealAccess(Placement viewer, PermissionScope? view, PermissionScope? close, PermissionScope? edit)
    {
        _viewer = viewer;
        _view = view;
        _close = close;
        _edit = edit;
    }

    public static async Task<DealAccess> LoadAsync(
        KeystoneDbContext database,
        MemberPermissions permissions,
        RequestTenantContext tenant,
        MonthKey currentMonth,
        CancellationToken cancellationToken) =>
        new(
            await ViewerPlacement.InMonthAsync(database, tenant.Required.MemberId, currentMonth, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.DealsView, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.DealsClose, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.DealsEdit, cancellationToken));

    /// <summary>Whether the viewer may see at least some of this pod's deals (with Own, only in their own pod).</summary>
    public bool CanSeePod(Guid teamId, Guid podId) => Reaches(_view, teamId, podId);

    /// <summary>Whether the viewer may log deals for at least someone in this pod.</summary>
    public bool CanLogInPod(Guid teamId, Guid podId) => Reaches(_close, teamId, podId);

    public bool CanSee(Guid closedBy, Guid teamId, Guid podId) => Covers(_view, new Placement(closedBy, teamId, podId));

    public bool CanLogFor(Guid closedBy, Guid teamId, Guid podId) => Covers(_close, new Placement(closedBy, teamId, podId));

    public bool CanChange(Guid closedBy, Guid teamId, Guid podId) => Covers(_edit, new Placement(closedBy, teamId, podId));

    private bool Covers(PermissionScope? scope, Placement person) =>
        scope is { } granted && ScopeRules.Covers(granted, _viewer, person);

    private bool Reaches(PermissionScope? scope, Guid teamId, Guid podId) => scope switch
    {
        null => false,
        PermissionScope.Own => _viewer.TeamId == teamId && _viewer.PodId == podId,
        { } granted => ScopeRules.Covers(granted, _viewer, new Placement(Guid.Empty, teamId, podId)),
    };
}