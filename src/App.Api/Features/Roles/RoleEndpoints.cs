using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Roles;

/// <summary>
/// REQ-SETUP-004 Roles and access: routes and messages. Reading lives in RoleEndpoints.Read, creating, changing and
/// deleting roles in RoleEndpoints.Changes, giving and taking roles in RoleEndpoints.People. Every route needs
/// "Manage roles", which only the Admin role has (AC-1).
/// </summary>
public static partial class RoleEndpoints
{
    public const string DeniedMessage = "Only an Admin can manage roles.";
    public const string RoleNotFoundMessage = "This role doesn't exist or was removed.";
    public const string MemberNotFoundMessage = "This person doesn't exist or was removed.";
    public const string BlankNameMessage = "Enter a name.";
    public const string TooLongMessage = "A name can be at most 100 characters.";
    public const string AccessMessage = "Choose accesses from the list, each once.";
    public const string ScopeMessage = "Choose whose data each access covers: Own, Pod, Team or Company.";
    public const string AdminLockedMessage = "The Admin role can't be changed or deleted.";
    public const string AdminNeedsSomeoneMessage = "The Admin role needs at least one person.";
    public const string OwnRolesMessage = "Ask another Admin to change your own roles.";

    /// <summary>Name checks run in PostgreSQL as lower(name) = @name.</summary>
    private const string SqlLower = "Translated to PostgreSQL lower(); culture-aware .NET overloads aren't translated.";

    public static IEndpointRouteBuilder MapRoleEndpoints(this IEndpointRouteBuilder app)
    {
        var roles = app.MapGroup("/api/roles").RequirePermission(PermissionCodes.RolesManage, DeniedMessage);
        roles.MapGet("/", GetAsync);
        roles.MapPost("/", CreateAsync);
        roles.MapPut("/{roleId:guid}", ChangeAsync);
        roles.MapDelete("/{roleId:guid}", DeleteAsync);
        roles.MapPut("/{roleId:guid}/people/{memberId:guid}", GiveAsync);
        roles.MapDelete("/{roleId:guid}/people/{memberId:guid}", TakeAsync);
        return app;
    }

    /// <summary>AC-3.</summary>
    public static string NameTakenMessage(string name) => $"There is already a role called {name}.";

    /// <summary>Saves; a name clash that slipped past the check (two saves at once) is caught by the unique index.</summary>
    private static async Task<IResult> SaveAsync(
        KeystoneDbContext database, string name, int successStatus, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ProblemResponses.Conflict(NameTakenMessage(name));
        }

        var body = await ReadAsync(database, cancellationToken);
        return successStatus == StatusCodes.Status201Created ? Results.Created((string?)null, body) : Results.Ok(body);
    }

    private static IResult? NameProblem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ProblemResponses.Validation("name", BlankNameMessage);
        }

        return OrganisationNameRules.Normalise(name) is null ? ProblemResponses.Validation("name", TooLongMessage) : null;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1862", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1304", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1311", Justification = SqlLower)]
    private static Task<bool> NameTakenAsync(KeystoneDbContext database, string name, Guid? exceptRoleId, CancellationToken cancellationToken)
    {
        var lower = name.ToLowerInvariant();
        return database.Roles.AnyAsync(role => role.Name.ToLower() == lower && role.Id != exceptRoleId, cancellationToken);
    }
}