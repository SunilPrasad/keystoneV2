using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Targets;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Home;

/// <summary>REQ-HOME-001 Team Home: brokerage against target. Reads only.</summary>
public static partial class HomeEndpoints
{
    public const string DeniedMessage = "You don't have permission to see a team's brokerage.";
    public const string MonthMessage = "Choose this month or an earlier one.";
    public const string TeamNotFoundMessage = "This team doesn't exist or isn't in your part of the company.";

    /// <summary>How many months back the reporting-month picker goes, this month included.</summary>
    private const int PickerMonths = 13;

    public static IEndpointRouteBuilder MapHomeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/home", GetAsync).RequirePermission(PermissionCodes.MembersView, DeniedMessage);
        return app;
    }

    private static async Task<IResult> GetAsync(
        string? teamId,
        string? month,
        KeystoneDbContext database,
        CompanyCalendarService calendarService,
        MemberPermissions permissions,
        RequestTenantContext tenant,
        TeamTargets targets,
        CancellationToken cancellationToken)
    {
        var calendar = await calendarService.GetAsync(cancellationToken);
        var reportingMonth = calendar.CurrentMonth;
        if (!string.IsNullOrWhiteSpace(month) && (!MonthKey.TryParse(month, out reportingMonth) || reportingMonth > calendar.CurrentMonth))
        {
            return ProblemResponses.Validation("month", MonthMessage);
        }

        Guid? wantedTeam = null;
        if (!string.IsNullOrWhiteSpace(teamId))
        {
            if (!Guid.TryParse(teamId, out var parsed))
            {
                return ProblemResponses.NotFound(TeamNotFoundMessage);
            }

            wantedTeam = parsed;
        }

        var access = await HomeAccess.LoadAsync(database, permissions, tenant, calendar.CurrentMonth, cancellationToken);
        var teams = (await database.Teams.AsNoTracking().OrderBy(team => team.Name).Select(team => new HomeTeamOption(team.Id, team.Name)).ToListAsync(cancellationToken))
            .Where(team => access.CanSeeTeam(team.Id))
            .ToList();
        var chosen = wantedTeam is { } id ? teams.SingleOrDefault(team => team.Id == id) : teams.FirstOrDefault();
        if (chosen is null && wantedTeam is not null)
        {
            return ProblemResponses.NotFound(TeamNotFoundMessage);
        }

        var months = Enumerable.Range(0, PickerMonths).Select(back => calendar.CurrentMonth.AddMonths(-back).ToString()).ToList();
        var brokerage = chosen is null
            ? null
            : await BrokerageAsync(new BrokerageQuery(database, targets, calendar, chosen.Id, reportingMonth, access.CanSeePodPay(chosen.Id)), cancellationToken);
        return Results.Ok(new HomeResponse(calendar.CurrentMonth.ToString(), reportingMonth.ToString(), months, teams, chosen?.Id, brokerage));
    }

    /// <summary>What the brokerage report needs to read one team's year.</summary>
    private sealed record BrokerageQuery(
        KeystoneDbContext Database,
        TeamTargets Targets,
        CompanyCalendarSettings Calendar,
        Guid TeamId,
        MonthKey ReportingMonth,
        bool ShowPodPay);
}