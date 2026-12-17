using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Permissions;

/// <summary>Who has been given a permission through an ordinary role (REQ-SETUP-004).</summary>
public static class PermissionHolders
{
    /// <summary>
    /// The members whose roles include <paramref name="code"/>, leaving out those who have it only by being Admin: the
    /// Admin role holds every permission, which doesn't make an Admin, for example, someone who closes deals (AC-10).
    /// </summary>
    public static async Task<IReadOnlySet<Guid>> MemberIdsAsync(KeystoneDbContext database, string code, CancellationToken cancellationToken)
    {
        var ids = await database.RolePermissions.AsNoTracking()
            .Where(grant => grant.PermissionCode == code)
            .Join(database.Roles.Where(role => !role.IsAdmin), grant => grant.RoleId, role => role.Id, (grant, role) => role.Id)
            .Join(database.RoleMembers, roleId => roleId, link => link.RoleId, (roleId, link) => link.MemberId)
            .Distinct()
            .ToListAsync(cancellationToken);
        return ids.ToHashSet();
    }
}