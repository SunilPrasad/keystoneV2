using App.Api.Platform.Tenancy;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Permissions;

/// <summary>
/// What the signed-in member may do, from their security groups (REQ-SETUP-004): permissions add up, and when two
/// groups give the same action the wider scope wins. The Admin group always has every permission at Company scope.
/// Loaded once per request.
/// </summary>
public sealed class MemberPermissions(KeystoneDbContext database, RequestTenantContext tenantContext)
{
    private IReadOnlyDictionary<string, PermissionScope>? _granted;

    public async Task<PermissionScope?> ScopeOfAsync(string code, CancellationToken cancellationToken)
    {
        var granted = _granted ??= await LoadAsync(cancellationToken);
        return granted.TryGetValue(code, out var scope) ? scope : null;
    }

    /// <summary>Every permission the member has, for the app to show or hide pages (the API still checks each call).</summary>
    public async Task<IReadOnlyDictionary<string, PermissionScope>> AllAsync(CancellationToken cancellationToken) =>
        _granted ??= await LoadAsync(cancellationToken);

    private async Task<IReadOnlyDictionary<string, PermissionScope>> LoadAsync(CancellationToken cancellationToken)
    {
        if (tenantContext.ActingMemberId is not { } memberId)
        {
            return new Dictionary<string, PermissionScope>();
        }

        var groups = await database.SecurityGroupMembers
            .AsNoTracking()
            .Where(link => link.MemberId == memberId)
            .Join(database.SecurityGroups, link => link.SecurityGroupId, group => group.Id, (link, group) => new { group.Id, group.IsSystem })
            .ToListAsync(cancellationToken);

        if (groups.Any(group => group.IsSystem))
        {
            return await database.Permissions
                .AsNoTracking()
                .ToDictionaryAsync(permission => permission.Code, _ => PermissionScope.Company, cancellationToken);
        }

        var groupIds = groups.Select(group => group.Id).ToList();
        var grants = await database.SecurityGroupPermissions
            .AsNoTracking()
            .Where(grant => groupIds.Contains(grant.SecurityGroupId))
            .Select(grant => new { grant.PermissionCode, grant.Scope })
            .ToListAsync(cancellationToken);

        return grants
            .GroupBy(grant => grant.PermissionCode)
            .ToDictionary(group => group.Key, group => group.Max(grant => grant.Scope));
    }
}