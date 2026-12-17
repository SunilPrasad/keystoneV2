using App.Api.Platform.Tenancy;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Permissions;

/// <summary>
/// What the signed-in member may do, from their roles (REQ-SETUP-004): permissions add up, and when two roles give
/// the same action the wider scope wins. The Admin role always has every permission at Company scope.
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

        var roles = await database.RoleMembers
            .AsNoTracking()
            .Where(link => link.MemberId == memberId)
            .Join(database.Roles, link => link.RoleId, role => role.Id, (link, role) => new { role.Id, role.IsAdmin })
            .ToListAsync(cancellationToken);

        if (roles.Any(role => role.IsAdmin))
        {
            return await database.Permissions
                .AsNoTracking()
                .ToDictionaryAsync(permission => permission.Code, _ => PermissionScope.Company, cancellationToken);
        }

        var roleIds = roles.Select(role => role.Id).ToList();
        var grants = await database.RolePermissions
            .AsNoTracking()
            .Where(grant => roleIds.Contains(grant.RoleId))
            .Select(grant => new { grant.PermissionCode, grant.Scope })
            .ToListAsync(cancellationToken);

        return grants
            .GroupBy(grant => grant.PermissionCode)
            .ToDictionary(group => group.Key, group => RoleRules.Widest(group.Select(grant => grant.Scope)));
    }
}