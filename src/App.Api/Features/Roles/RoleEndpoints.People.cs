using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Tenancy;
using App.Domain.Security;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Roles;

// REQ-SETUP-004: give a person a role, or take it away. A person can have several roles (AC-4).
public static partial class RoleEndpoints
{
    private static async Task<IResult> GiveAsync(
        Guid roleId,
        Guid memberId,
        KeystoneDbContext database,
        RequestTenantContext tenant,
        AuditLog audit,
        CancellationToken cancellationToken)
    {
        var (role, problem) = await FindAsync(roleId, memberId, database, tenant, cancellationToken);
        if (role is null)
        {
            return problem!;
        }

        if (!await database.RoleMembers.AnyAsync(link => link.RoleId == roleId && link.MemberId == memberId, cancellationToken))
        {
            database.RoleMembers.Add(new RoleMember { RoleId = roleId, MemberId = memberId });
            audit.Add("role.person_added", "role", roleId, null, new { Role = role.Name, MemberId = memberId });
            await database.SaveChangesAsync(cancellationToken);
        }

        return Results.Ok(await ReadAsync(database, cancellationToken));
    }

    private static async Task<IResult> TakeAsync(
        Guid roleId,
        Guid memberId,
        KeystoneDbContext database,
        RequestTenantContext tenant,
        AuditLog audit,
        CancellationToken cancellationToken)
    {
        var (role, problem) = await FindAsync(roleId, memberId, database, tenant, cancellationToken);
        if (role is null)
        {
            return problem!;
        }

        var link = await database.RoleMembers.SingleOrDefaultAsync(row => row.RoleId == roleId && row.MemberId == memberId, cancellationToken);
        if (link is not null)
        {
            var peopleInRole = await database.RoleMembers.CountAsync(row => row.RoleId == roleId, cancellationToken);
            if (RoleRules.LeavesAdminRoleEmpty(role.IsAdmin, peopleInRole))
            {
                return ProblemResponses.Conflict(AdminNeedsSomeoneMessage);
            }

            database.RoleMembers.Remove(link);
            audit.Add("role.person_removed", "role", roleId, new { Role = role.Name, MemberId = memberId }, null);
            await database.SaveChangesAsync(cancellationToken);
        }

        return Results.Ok(await ReadAsync(database, cancellationToken));
    }

    /// <summary>The role and person, if both exist in this company. AC-6: nobody changes their own roles.</summary>
    private static async Task<(Role? Role, IResult? Problem)> FindAsync(
        Guid roleId, Guid memberId, KeystoneDbContext database, RequestTenantContext tenant, CancellationToken cancellationToken)
    {
        var role = await database.Roles.AsNoTracking().SingleOrDefaultAsync(row => row.Id == roleId, cancellationToken);
        if (role is null)
        {
            return (null, ProblemResponses.NotFound(RoleNotFoundMessage));
        }

        if (!await database.Members.AnyAsync(member => member.Id == memberId, cancellationToken))
        {
            return (null, ProblemResponses.NotFound(MemberNotFoundMessage));
        }

        return RoleRules.IsOwnChange(tenant.Required.MemberId, memberId)
            ? (null, ProblemResponses.Conflict(OwnRolesMessage))
            : (role, null);
    }
}