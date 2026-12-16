using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Settings;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Teams;

// REQ-SETUP-002: list, add, rename and remove teams, and change a team's weekly off day.
public static partial class TeamEndpoints
{
    private static async Task<IResult> GetTeamsAsync(
        KeystoneDbContext database, CompanyCalendarService calendar, CancellationToken cancellationToken) =>
        Results.Ok(await ReadAsync(database, calendar, cancellationToken));

    private static async Task<IResult> AddTeamAsync(
        NameRequest request, KeystoneDbContext database, CompanyCalendarService calendar, AuditLog audit, CancellationToken cancellationToken)
    {
        if (NameProblem(request.Name) is { } invalid)
        {
            return invalid;
        }

        var name = OrganisationNameRules.Normalise(request.Name)!;
        if (await TeamNameTakenAsync(database, name, exceptTeamId: null, cancellationToken))
        {
            return ProblemResponses.Conflict(TeamExistsMessage(name));
        }

        // AC-3: a new team starts with one pod called "Pod A".
        var team = new Team { Id = Guid.NewGuid(), Name = name };
        var pod = new Pod { Id = Guid.NewGuid(), TeamId = team.Id, Name = FirstPodName };
        database.Teams.Add(team);
        database.Pods.Add(pod);
        audit.Add("team.created", "team", team.Id, null, new { team.Name });
        audit.Add("pod.created", "pod", pod.Id, null, new { pod.Name, Team = team.Name });

        return await SaveAsync(database, TeamExistsMessage(name), StatusCodes.Status201Created, calendar, cancellationToken);
    }

    private static async Task<IResult> RenameTeamAsync(
        Guid teamId, NameRequest request, KeystoneDbContext database, CompanyCalendarService calendar, AuditLog audit, CancellationToken cancellationToken)
    {
        var team = await database.Teams.SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null)
        {
            return ProblemResponses.NotFound(TeamNotFoundMessage);
        }

        if (NameProblem(request.Name) is { } invalid)
        {
            return invalid;
        }

        var name = OrganisationNameRules.Normalise(request.Name)!;
        if (name == team.Name)
        {
            return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
        }

        if (await TeamNameTakenAsync(database, name, team.Id, cancellationToken))
        {
            return ProblemResponses.Conflict(TeamExistsMessage(name));
        }

        audit.Add("team.renamed", "team", team.Id, new { team.Name }, new { Name = name });
        team.Name = name;
        return await SaveAsync(database, TeamExistsMessage(name), StatusCodes.Status200OK, calendar, cancellationToken);
    }

    private static async Task<IResult> ChangeWeeklyOffAsync(
        Guid teamId,
        TeamWeeklyOffRequest request,
        KeystoneDbContext database,
        CompanyCalendarService calendar,
        AuditLog audit,
        CancellationToken cancellationToken)
    {
        var team = await database.Teams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null)
        {
            return ProblemResponses.NotFound(TeamNotFoundMessage);
        }

        if (request.Choice == TeamWeeklyOffChoice.Day && request.Day is null)
        {
            return ProblemResponses.Validation("day", DayNeededMessage);
        }

        if (!MonthKey.TryParse(request.FromMonth, out var fromMonth))
        {
            return ProblemResponses.Validation("fromMonth", "Choose the month the change applies from.");
        }

        var currentMonth = (await calendar.GetAsync(cancellationToken)).CurrentMonth;
        var wanted = new TeamWeeklyOffChange(
            fromMonth, request.Choice, request.Choice == TeamWeeklyOffChoice.Day ? request.Day : null);
        var rows = await database.TeamWeeklyOff.Where(row => row.TeamId == teamId).ToListAsync(cancellationToken);
        var inForce = TeamWeeklyOffSchedule.ChangeFor(fromMonth, rows.Select(TeamReader.ToDomain));
        var before = inForce ?? new TeamWeeklyOffChange(fromMonth, TeamWeeklyOffChoice.CompanyDefault, null);
        if (before.Choice == wanted.Choice && before.Day == wanted.Day)
        {
            return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
        }

        if (fromMonth < currentMonth)
        {
            return ProblemResponses.Validation("fromMonth", PastMonthMessage);
        }

        var existing = rows.SingleOrDefault(row => row.FromMonth == fromMonth.FirstDay);
        if (existing is null)
        {
            database.TeamWeeklyOff.Add(new TeamWeeklyOff
            {
                TeamId = teamId,
                FromMonth = fromMonth.FirstDay,
                Choice = wanted.Choice,
                DayOfWeek = wanted.Day,
            });
        }
        else
        {
            existing.Choice = wanted.Choice;
            existing.DayOfWeek = wanted.Day;
        }

        audit.Add("team.weekly_off_changed", "team", teamId, Snapshot(team.Name, before, fromMonth), Snapshot(team.Name, wanted, fromMonth));
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
    }

    private static async Task<IResult> RemoveTeamAsync(
        Guid teamId, KeystoneDbContext database, CompanyCalendarService calendar, AuditLog audit, CancellationToken cancellationToken)
    {
        var team = await database.Teams.SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null)
        {
            return ProblemResponses.NotFound(TeamNotFoundMessage);
        }

        var currentMonth = (await calendar.GetAsync(cancellationToken)).CurrentMonth;
        var people = await PeopleOnRosterAsync(database, currentMonth, line => line.TeamId == teamId, cancellationToken);
        if (people > 0)
        {
            return ProblemResponses.Conflict(StillOnRosterMessage(people, team.Name));
        }

        // AC-7: removal is soft, so past months still show the names. The team's pods go with it.
        var pods = await database.Pods.Where(pod => pod.TeamId == teamId).ToListAsync(cancellationToken);
        database.Pods.RemoveRange(pods);
        database.Teams.Remove(team);
        audit.Add("team.removed", "team", team.Id, new { team.Name, Pods = pods.Select(pod => pod.Name).ToList() }, null);
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, calendar, cancellationToken));
    }
}