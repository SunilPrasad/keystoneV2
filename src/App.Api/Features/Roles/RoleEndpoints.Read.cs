using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Roles;

// REQ-SETUP-004: the Roles screen.
public static partial class RoleEndpoints
{
    private static async Task<IResult> GetAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        Results.Ok(await ReadAsync(database, cancellationToken));

    /// <summary>Four queries whatever the number of roles: roles, their accesses, their people and the access list.</summary>
    private static async Task<RolesResponse> ReadAsync(KeystoneDbContext database, CancellationToken cancellationToken)
    {
        var roles = await database.Roles.AsNoTracking()
            .OrderByDescending(role => role.IsAdmin).ThenBy(role => role.Name)
            .Select(role => new { role.Id, role.Name, role.IsAdmin })
            .ToListAsync(cancellationToken);
        var grants = await database.RolePermissions.AsNoTracking()
            .Select(grant => new { grant.RoleId, grant.PermissionCode, grant.Scope })
            .ToListAsync(cancellationToken);
        var people = await database.Members.AsNoTracking()
            .OrderBy(member => member.Name)
            .Select(member => new RolePersonResponse(member.Id, member.Name))
            .ToListAsync(cancellationToken);
        var links = await database.RoleMembers.AsNoTracking()
            .Select(link => new { link.RoleId, link.MemberId })
            .ToListAsync(cancellationToken);

        // The access list is shared by every company; Admin-only accesses are never offered (AC-1).
        var accesses = await database.Permissions.AsNoTracking()
            .Where(permission => !permission.IsAdminOnly)
            .OrderBy(permission => permission.SortOrder)
            .Select(permission => new AccessResponse(permission.Code, permission.Name, permission.Area, permission.IsSensitive, permission.IsCompanyOnly))
            .ToListAsync(cancellationToken);
        var order = accesses.Select((access, index) => (access.Code, index)).ToDictionary(pair => pair.Code, pair => pair.index);
        var holders = links.ToLookup(link => link.RoleId, link => link.MemberId);

        return new RolesResponse(
            [.. roles.Select(role => new RoleResponse(
                role.Id,
                role.Name,
                role.IsAdmin,
                [.. grants.Where(grant => grant.RoleId == role.Id && order.ContainsKey(grant.PermissionCode))
                    .OrderBy(grant => order[grant.PermissionCode])
                    .Select(grant => new RoleAccessResponse(grant.PermissionCode, grant.Scope))],
                [.. people.Where(person => holders[role.Id].Contains(person.MemberId))]))],
            accesses,
            people);
    }
}