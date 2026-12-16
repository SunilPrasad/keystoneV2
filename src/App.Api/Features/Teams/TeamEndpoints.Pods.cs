using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Settings;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Teams;

// REQ-SETUP-002: add, rename and remove pods.
public static partial class TeamEndpoints
{
    private static async Task<IResult> AddPodAsync(
        Guid teamId, NameRequest request, KeystoneDbContext database, CompanyCalendarService calendar, AuditLog audit, CancellationToken cancellationToken)
    {
        var team = await database.Teams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null)
        {
            return ProblemResponses.NotFound(TeamNotFoundMessage);
        }

        if (NameProblem(request.Name) is { } invalid)
        {
            return invalid;
        }

        var name = OrganisationNameRules.Normalise(request.Name)!;
        if (await PodNameTakenAsync(database, teamId, name, exceptPodId: null, cancellationToken))
        {
            return ProblemResponses.Conflict(PodExistsMessage(name));
        }

        var pod = new Pod { Id = Guid.NewGuid(), TeamId = teamId, Name = name };
        database.Pods.Add(pod);
        audit.Add("pod.created", "pod", pod.Id, null, new { pod.Name, Team = team.Name });
        return await SaveAsync(database, PodExistsMessage(name), StatusCodes.Status201Created, calendar, cancellationToken);
    }

    private static async Task<IResult> RenamePodAsync(
        Guid teamId,
        Guid podId,
        NameRequest request,
        KeystoneDbContext database,
        CompanyCalendarService calendar,
        AuditLog audit,
        CancellationToken cancellationToken)
    {
        var pod = await database.Pods.SingleOrDefaultAsync(row => row.Id == podId && row.TeamId == teamId, cancellationToken);
        if (pod is null)
        {
            return ProblemResponses.NotFound(PodNotFoundMessage);
        }

        if (NameProblem(request.Name) is { } invalid)
        {
            return invalid;
        }

        var name = OrganisationNameRules.Normalise(request.Name)!;
        if (name == pod.Name)
        {
            return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
        }

        if (await PodNameTakenAsync(database, teamId, name, pod.Id, cancellationToken))
        {
            return ProblemResponses.Conflict(PodExistsMessage(name));
        }

        audit.Add("pod.renamed", "pod", pod.Id, new { pod.Name }, new { Name = name });
        pod.Name = name;
        return await SaveAsync(database, PodExistsMessage(name), StatusCodes.Status200OK, calendar, cancellationToken);
    }

    private static async Task<IResult> RemovePodAsync(
        Guid teamId, Guid podId, KeystoneDbContext database, CompanyCalendarService calendar, AuditLog audit, CancellationToken cancellationToken)
    {
        var pod = await database.Pods.SingleOrDefaultAsync(row => row.Id == podId && row.TeamId == teamId, cancellationToken);
        if (pod is null)
        {
            return ProblemResponses.NotFound(PodNotFoundMessage);
        }

        if (await database.Pods.CountAsync(row => row.TeamId == teamId, cancellationToken) == 1)
        {
            return ProblemResponses.Conflict(LastPodMessage);
        }

        var currentMonth = (await calendar.GetAsync(cancellationToken)).CurrentMonth;
        var people = await PeopleOnRosterAsync(database, currentMonth, line => line.PodId == podId, cancellationToken);
        if (people > 0)
        {
            return ProblemResponses.Conflict(StillOnRosterMessage(people, pod.Name));
        }

        database.Pods.Remove(pod);
        audit.Add("pod.removed", "pod", pod.Id, new { pod.Name }, null);
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
    }
}