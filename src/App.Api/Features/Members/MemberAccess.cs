using App.Api.Platform.Permissions;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

/// <summary>
/// Who the signed-in member may see, manage and see the pay of (REQ-SETUP-003 AC-1), judged against where each
/// member sits this month. A permission at Pod or Team scope covers the viewer's own pod or team this month.
/// </summary>
internal sealed class MemberAccess
{
    private readonly PermissionScope? _view;
    private readonly PermissionScope? _manage;
    private readonly PermissionScope? _pay;

    private MemberAccess(Placement viewer, PermissionScope? view, PermissionScope? manage, PermissionScope? pay)
    {
        Viewer = viewer;
        _view = view;
        _manage = manage;
        _pay = pay;
    }

    public Placement Viewer { get; }

    public bool CanAddAnywhere => _manage == PermissionScope.Company;

    public bool HasManage => _manage is not null;

    public static async Task<MemberAccess> LoadAsync(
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

        return new MemberAccess(
            new Placement(memberId, line?.TeamId, line?.PodId),
            await permissions.ScopeOfAsync(PermissionCodes.MembersView, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.MembersManage, cancellationToken),
            await permissions.ScopeOfAsync(PermissionCodes.SalariesView, cancellationToken));
    }

    /// <summary>Managing someone implies seeing them.</summary>
    public bool CanView(Placement member) => Covers(_view, member) || Covers(_manage, member);

    public bool CanManage(Placement member) => Covers(_manage, member);

    public bool CanViewPay(Placement member) => Covers(_pay, member);

    /// <summary>A pod's Pod Pay is visible when the viewer may see pay for that pod.</summary>
    public bool CanViewPodPay(Guid teamId, Guid podId) => Covers(_pay, new Placement(Guid.Empty, teamId, podId));

    public bool CanViewPod(Guid teamId, Guid podId)
    {
        var pod = new Placement(Guid.Empty, teamId, podId);
        return Covers(_view, pod) || Covers(_manage, pod);
    }

    /// <summary>Whether a new roster line may be placed in this team and pod.</summary>
    public bool CanPlace(Guid teamId, Guid? podId) => Covers(_manage, new Placement(Guid.Empty, teamId, podId));

    private bool Covers(PermissionScope? scope, Placement member) =>
        scope is { } granted && ScopeRules.Covers(granted, Viewer, member);
}