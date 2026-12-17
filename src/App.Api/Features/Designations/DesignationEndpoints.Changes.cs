using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Designations;

// REQ-SETUP-008: add, rename and delete a designation. AC-8: every change is in the audit log.
public static partial class DesignationEndpoints
{
    private static async Task<IResult> CreateAsync(
        DesignationRequest request, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var (name, problem) = await CheckNameAsync(database, request.Name, null, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var designation = new Designation { Id = Guid.NewGuid(), Name = name! };
        database.Designations.Add(designation);
        audit.Add("designation.created", "designation", designation.Id, null, new { designation.Name });
        return await SaveAsync(database, designation.Name, StatusCodes.Status201Created, cancellationToken);
    }

    /// <summary>Renaming changes the label everywhere it shows, since people point to the designation.</summary>
    private static async Task<IResult> RenameAsync(
        Guid designationId, DesignationRequest request, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var designation = await database.Designations.SingleOrDefaultAsync(row => row.Id == designationId, cancellationToken);
        if (designation is null)
        {
            return ProblemResponses.NotFound(NotFoundMessage);
        }

        var (name, problem) = await CheckNameAsync(database, request.Name, designation.Id, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (name != designation.Name)
        {
            audit.Add("designation.renamed", "designation", designation.Id, new { designation.Name }, new { Name = name });
            designation.Name = name!;
        }

        return await SaveAsync(database, designation.Name, StatusCodes.Status200OK, cancellationToken);
    }

    /// <summary>
    /// AC-4: a designation that people have can be deleted (the screen confirms first); they are left without one.
    /// The designation is removed softly, so old audit entries still make sense.
    /// </summary>
    private static async Task<IResult> DeleteAsync(
        Guid designationId, KeystoneDbContext database, AuditLog audit, CancellationToken cancellationToken)
    {
        var designation = await database.Designations.SingleOrDefaultAsync(row => row.Id == designationId, cancellationToken);
        if (designation is null)
        {
            return ProblemResponses.NotFound(NotFoundMessage);
        }

        var holders = await database.Members.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter])
            .Where(member => member.DesignationId == designation.Id)
            .ToListAsync(cancellationToken);
        foreach (var member in holders)
        {
            member.DesignationId = null;
        }

        audit.Add(
            "designation.deleted",
            "designation",
            designation.Id,
            new { designation.Name, People = holders.Select(member => member.Id) },
            null);
        database.Designations.Remove(designation);
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, cancellationToken));
    }
}