using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Teams;

/// <summary>REQ-SETUP-002 Teams and pods. Every endpoint needs "Manage teams and pods".</summary>
public static class TeamEndpoints
{
    public const string DeniedMessage = "You don't have permission to manage teams and pods.";
    public const string BlankNameMessage = "Enter a name.";
    public const string TooLongMessage = "A name can be at most 100 characters.";
    public const string TeamNotFoundMessage = "This team doesn't exist or was removed.";
    public const string PodNotFoundMessage = "This pod doesn't exist or was removed.";
    public const string LastPodMessage = "A team needs at least one pod. Add another pod first, or remove the team.";
    public const string PastMonthMessage = "A weekly off day change can't start in a past month.";
    public const string DayNeededMessage = "Choose the team's weekly off day.";
    public const string FirstPodName = "Pod A";

    /// <summary>Name checks run in PostgreSQL as lower(name) = @name, the same rule as the unique index.</summary>
    private const string SqlLower = "Translated to PostgreSQL lower(); culture-aware .NET overloads aren't translated.";

    public static void MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var teams = app.MapGroup("/api/teams").RequirePermission(PermissionCodes.OrganisationManage, DeniedMessage);
        teams.MapGet("/", GetTeamsAsync);
        teams.MapPost("/", AddTeamAsync);
        teams.MapPut("/{teamId:guid}", RenameTeamAsync);
        teams.MapPut("/{teamId:guid}/weekly-off", ChangeWeeklyOffAsync);
        teams.MapDelete("/{teamId:guid}", RemoveTeamAsync);
        teams.MapPost("/{teamId:guid}/pods", AddPodAsync);
        teams.MapPut("/{teamId:guid}/pods/{podId:guid}", RenamePodAsync);
        teams.MapDelete("/{teamId:guid}/pods/{podId:guid}", RemovePodAsync);
    }

    public static string TeamExistsMessage(string name) => $"A team called \"{name}\" already exists.";

    public static string PodExistsMessage(string name) => $"This team already has a pod called \"{name}\".";

    public static string StillOnRosterMessage(int people, string name) =>
        $"Move or end the roster lines of the {OrganisationNameRules.People(people)} in {name} first.";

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

        if (!TryParseMonth(request.FromMonth, out var fromMonth))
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

    private static async Task<TeamsResponse> ReadAsync(
        KeystoneDbContext database, CompanyCalendarService calendar, CancellationToken cancellationToken) =>
        await TeamReader.ReadAsync(database, (await calendar.GetAsync(cancellationToken)).CurrentMonth, cancellationToken);

    /// <summary>Saves; a name clash that slipped past the check (two saves at once) is caught by the unique index.</summary>
    private static async Task<IResult> SaveAsync(
        KeystoneDbContext database, string nameTakenMessage, int successStatus, CompanyCalendarService calendar, CancellationToken cancellationToken)
    {
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ProblemResponses.Conflict(nameTakenMessage);
        }

        var body = await ReadAsync(database, calendar, cancellationToken);
        return successStatus == StatusCodes.Status201Created ? Results.Created((string?)null, body) : Results.Ok(body);
    }

    /// <summary>AC-6: distinct people with a roster line in the current month or later.</summary>
    private static Task<int> PeopleOnRosterAsync(
        KeystoneDbContext database,
        MonthKey currentMonth,
        System.Linq.Expressions.Expression<Func<RosterLine, bool>> where,
        CancellationToken cancellationToken)
    {
        var firstDay = currentMonth.FirstDay;
        return database.Roster
            .Where(where)
            .Where(line => line.UntilMonth == null || line.UntilMonth >= firstDay)
            .Select(line => line.MemberId)
            .Distinct()
            .CountAsync(cancellationToken);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1862", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1304", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1311", Justification = SqlLower)]
    private static Task<bool> TeamNameTakenAsync(KeystoneDbContext database, string name, Guid? exceptTeamId, CancellationToken cancellationToken)
    {
        var lower = name.ToLowerInvariant();
        return database.Teams.AnyAsync(team => team.Name.ToLower() == lower && team.Id != exceptTeamId, cancellationToken);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1862", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1304", Justification = SqlLower)]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1311", Justification = SqlLower)]
    private static Task<bool> PodNameTakenAsync(
        KeystoneDbContext database, Guid teamId, string name, Guid? exceptPodId, CancellationToken cancellationToken)
    {
        var lower = name.ToLowerInvariant();
        return database.Pods.AnyAsync(
            pod => pod.TeamId == teamId && pod.Name.ToLower() == lower && pod.Id != exceptPodId, cancellationToken);
    }

    private static IResult? NameProblem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return ProblemResponses.Validation("name", BlankNameMessage);
        }

        return OrganisationNameRules.Normalise(name) is null ? ProblemResponses.Validation("name", TooLongMessage) : null;
    }

    private static bool TryParseMonth(string? text, out MonthKey month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            month = MonthKey.Parse(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static object Snapshot(string team, TeamWeeklyOffChange change, MonthKey fromMonth) => new
    {
        Team = team,
        Choice = change.Choice.ToString(),
        Day = change.Day?.ToString(),
        FromMonth = fromMonth.ToString(),
    };
}