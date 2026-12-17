using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

namespace App.Api.Features.Home;

/// <summary>
/// REQ-HOME-001 AC-8: a team's Home is for anyone whose "View Home" covers the whole team (REQ-SETUP-004 AC-9); Pod
/// Pay only for those who may also see the team's pay. Judged against where the viewer sits this month.
/// </summary>
internal sealed class HomeAccess
{
    private readonly Placement _viewer;
    private readonly PermissionScope? _view;
    private readonly PermissionScope? _pay;

    private HomeAccess(Placement viewer, PermissionScope? view, PermissionScope? pay)
    {
        _viewer = viewer;
        _view = view;
        _pay = pay;
    }

    public static async Task<HomeAccess> LoadAsync(
        KeystoneDbContext database,
        MemberPermissions permissions,
        RequestTenantContext tenant,
        MonthKey currentMonth,
        CancellationToken cancellationToken) =>
        new(
            await ViewerPlacement.InMonthAsync(database, tenant.Required.MemberId, currentMonth, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.HomeView, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.SalariesView, cancellationToken));

    public bool CanSeeTeam(Guid teamId) => Covers(_view, teamId);

    public bool CanSeePodPay(Guid teamId) => Covers(_pay, teamId);

    private bool Covers(PermissionScope? scope, Guid teamId) =>
        scope is { } granted && ScopeRules.Covers(granted, _viewer, new Placement(Guid.Empty, teamId, null));
}