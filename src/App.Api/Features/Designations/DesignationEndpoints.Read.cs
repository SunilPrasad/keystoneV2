using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Designations;

// REQ-SETUP-008: the Designations screen.
public static partial class DesignationEndpoints
{
    private static async Task<IResult> GetAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        Results.Ok(await ReadAsync(database, cancellationToken));

    /// <summary>One query: each designation with how many people still in the company have it.</summary>
    private static async Task<DesignationsResponse> ReadAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        new(await database.Designations.AsNoTracking()
            .OrderBy(designation => designation.Name)
            .Select(designation => new DesignationResponse(
                designation.Id,
                designation.Name,
                database.Members.Count(member => member.DesignationId == designation.Id && member.LeftDate == null)))
            .ToListAsync(cancellationToken));
}