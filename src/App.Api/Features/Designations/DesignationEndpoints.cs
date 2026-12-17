using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Designations;

/// <summary>
/// REQ-SETUP-008 Designations: routes and messages. Reading lives in DesignationEndpoints.Read, adding, renaming and
/// deleting in DesignationEndpoints.Changes. Every route needs "Manage designations", which only the Admin role has
/// (AC-1). A designation is a label only: nothing else in Keystone depends on it (AC-5).
/// </summary>
public static partial class DesignationEndpoints
{
    public const string DeniedMessage = "Only an Admin can manage designations.";
    public const string NotFoundMessage = "This designation doesn't exist or was removed.";
    public const string BlankNameMessage = "Enter a name.";
    public const string TooLongMessage = "A name can be at most 100 characters.";

    /// <summary>Name checks run in PostgreSQL as lower(name) = @name, like the unique index.</summary>
    private const string SqlLower = "Translated to PostgreSQL lower(); culture-aware .NET overloads aren't translated.";

    public static IEndpointRouteBuilder MapDesignationEndpoints(this IEndpointRouteBuilder app)
    {
        var designations = app.MapGroup("/api/designations").RequirePermission(PermissionCodes.DesignationsManage, DeniedMessage);
        designations.MapGet("/", GetAsync);
        designations.MapPost("/", CreateAsync);
        designations.MapPut("/{designationId:guid}", RenameAsync);
        designations.MapDelete("/{designationId:guid}", DeleteAsync);
        return app;
    }

    /// <summary>AC-2.</summary>
    public static string NameTakenMessage(string name) => $"There is already a designation called {name}.";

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

    /// <summary>AC-2: a name, unique in the company ignoring capitals.</summary>
    private static async Task<(string? Name, IResult? Problem)> CheckNameAsync(
        KeystoneDbContext database, string? requested, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(requested))
        {
            return (null, ProblemResponses.Validation("name", BlankNameMessage));
        }

        if (OrganisationNameRules.Normalise(requested) is not { } name)
        {
            return (null, ProblemResponses.Validation("name", TooLongMessage));
        }

        return await NameTakenAsync(database, name, exceptId, cancellationToken)
            ? (null, ProblemResponses.Conflict(NameTakenMessage(name)))
            : (name, null);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1862", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1304", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1311", Justification = SqlLower)]
    private static Task<bool> NameTakenAsync(KeystoneDbContext database, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var lower = name.ToLowerInvariant();
        return database.Designations.AnyAsync(row => row.Name.ToLower() == lower && row.Id != exceptId, cancellationToken);
    }
}