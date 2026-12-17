using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Domain.Organisation;
using App.Domain.Security;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Roles;

// REQ-SETUP-004: create, change and delete a role.
public static partial class RoleEndpoints
{
    private static async Task<IResult> CreateAsync(RoleRequest request, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var (checkedRole, problem) = await CheckAsync(request, null, database, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var role = new Role { Id = Guid.NewGuid(), Name = checkedRole!.Name };
        database.Roles.Add(role);
        AddAccesses(database, role.Id, checkedRole.Accesses);
        audit.Add("role.created", "role", role.Id, null, Snapshot(checkedRole));
        return await SaveAsync(database, role.Name, StatusCodes.Status201Created, cancellationToken);
    }

    /// <summary>Renames a role and replaces its accesses. AC-5: never the Admin role.</summary>
    private static async Task<IResult> ChangeAsync(
        Guid roleId, RoleRequest request, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var role = await database.Roles.SingleOrDefaultAsync(row => row.Id == roleId, cancellationToken);
        if (role is null)
        {
            return ProblemResponses.NotFound(RoleNotFoundMessage);
        }

        if (role.IsAdmin)
        {
            return ProblemResponses.Conflict(AdminLockedMessage);
        }

        var (checkedRole, problem) = await CheckAsync(request, role.Id, database, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var current = await database.RolePermissions.Where(grant => grant.RoleId == role.Id).ToListAsync(cancellationToken);
        var before = new CheckedRole(role.Name, [.. current.Select(grant => new RoleAccessResponse(grant.PermissionCode, grant.Scope))]);
        role.Name = checkedRole!.Name;
        database.RolePermissions.RemoveRange(current);
        AddAccesses(database, role.Id, checkedRole.Accesses);
        audit.Add("role.changed", "role", role.Id, Snapshot(before), Snapshot(checkedRole));
        return await SaveAsync(database, role.Name, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>
    /// AC-7: a role that people have can be deleted (the screen confirms first); they lose it at once. The role is
    /// removed softly; its accesses and people go with it. AC-5: never the Admin role.
    /// </summary>
    private static async Task<IResult> DeleteAsync(Guid roleId, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var role = await database.Roles.SingleOrDefaultAsync(row => row.Id == roleId, cancellationToken);
        if (role is null)
        {
            return ProblemResponses.NotFound(RoleNotFoundMessage);
        }

        if (role.IsAdmin)
        {
            return ProblemResponses.Conflict(AdminLockedMessage);
        }

        var grants = await database.RolePermissions.Where(grant => grant.RoleId == role.Id).ToListAsync(cancellationToken);
        var links = await database.RoleMembers.Where(link => link.RoleId == role.Id).ToListAsync(cancellationToken);
        audit.Add(
            "role.deleted",
            "role",
            role.Id,
            new
            {
                role.Name,
                Accesses = grants.Select(grant => new { grant.PermissionCode, Scope = grant.Scope.ToString() }),
                People = links.Select(link => link.MemberId),
            },
            null);
        database.RolePermissions.RemoveRange(grants);
        database.RoleMembers.RemoveRange(links);
        database.Roles.Remove(role);
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, cancellationToken));
    }

    /// <summary>AC-3: a unique name, and accesses from the list, each once with one scope.</summary>
    private static async Task<(CheckedRole? Role, IResult? Problem)> CheckAsync(
        RoleRequest request, Guid? roleId, KeystoneDbContext database, CancellationToken cancellationToken)
    {
        if (NameProblem(request.Name) is { } nameProblem)
        {
            return (null, nameProblem);
        }

        var name = OrganisationNameRules.Normalise(request.Name)!;
        if (await NameTakenAsync(database, name, roleId, cancellationToken))
        {
            return (null, ProblemResponses.Conflict(NameTakenMessage(name)));
        }

        var requested = request.Accesses ?? [];
        var offered = await database.Permissions.AsNoTracking()
            .Where(permission => !permission.IsAdminOnly)
            .ToDictionaryAsync(permission => permission.Code, permission => permission.IsCompanyOnly, cancellationToken);
        if (requested.Any(access => access.Code is null || !offered.ContainsKey(access.Code))
            || requested.Select(access => access.Code).Distinct().Count() != requested.Count)
        {
            return (null, ProblemResponses.Validation("accesses", AccessMessage));
        }

        var accesses = new List<RoleAccessResponse>();
        foreach (var access in requested)
        {
            var isCompanyOnly = offered[access.Code!];
            if (!isCompanyOnly && (access.Scope is not { } scope || !Enum.IsDefined(scope)))
            {
                return (null, ProblemResponses.Validation("accesses", ScopeMessage));
            }

            accesses.Add(new RoleAccessResponse(access.Code!, RoleRules.ScopeFor(isCompanyOnly, access.Scope ?? PermissionScope.Company)));
        }

        return (new CheckedRole(name, accesses), null);
    }

    private static void AddAccesses(KeystoneDbContext database, Guid roleId, IEnumerable<RoleAccessResponse> accesses) =>
        database.RolePermissions.AddRange(accesses.Select(access => new RolePermission
        {
            RoleId = roleId,
            PermissionCode = access.Code,
            Scope = access.Scope,
        }));

    private static object Snapshot(CheckedRole role) => new
    {
        role.Name,
        Accesses = role.Accesses.Select(access => new { access.Code, Scope = access.Scope.ToString() }),
    };

    /// <summary>A role's details once checked.</summary>
    private sealed record CheckedRole(string Name, IReadOnlyList<RoleAccessResponse> Accesses);
}