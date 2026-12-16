using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

namespace App.Api.Features.Deals;

/// <summary>
/// Which pods' deals the signed-in member may see and log (REQ-DEAL-001, access for now): both follow "View members",
/// judged against where they sit this month. A proper "Log deals" permission comes with security groups (#12).
/// </summary>
internal sealed class DealAccess
{
    private readonly Placement _viewer;
    private readonly PermissionScope? _view;

    private DealAccess(Placement viewer, PermissionScope? view)
    {
        _viewer = viewer;
        _view = view;
    }

    public static async Task<DealAccess> LoadAsync(
        KeystoneDbContext database,
        MemberPermissions permissions,
        RequestTenantContext tenant,
        MonthKey currentMonth,
        CancellationToken cancellationToken) =>
        new(
            await ViewerPlacement.InMonthAsync(database, tenant.Required.MemberId, currentMonth, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.MembersView, cancellationToken));

    public bool CanSeePod(Guid teamId, Guid podId) =>
        _view is { } scope && ScopeRules.Covers(scope, _viewer, new Placement(Guid.Empty, teamId, podId));

    /// <summary>For now, logging follows seeing.</summary>
    public bool CanLogFor(Guid teamId, Guid podId) => CanSeePod(teamId, podId);
}