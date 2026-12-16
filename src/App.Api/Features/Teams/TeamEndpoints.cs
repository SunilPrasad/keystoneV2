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
public static partial class TeamEndpoints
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

    private static object Snapshot(string team, TeamWeeklyOffChange change, MonthKey fromMonth) => new
    {
        Team = team,
        Choice = change.Choice.ToString(),
        Day = change.Day?.ToString(),
        FromMonth = fromMonth.ToString(),
    };
}