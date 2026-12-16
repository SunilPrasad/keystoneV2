using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Domain.Common;
using App.Domain.Plan;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

/// <summary>
/// REQ-PLAN-001 Monthly pod target: each pod's target is the team's target multiple × its Pod Pay, unless overridden.
/// Targets and settings change for this month or later only.
/// </summary>
public static partial class TargetEndpoints
{
    public const string ViewDeniedMessage = "You don't have permission to see targets.";
    public const string SetDeniedMessage = "You don't have permission to set targets.";
    public const string ScopeDeniedMessage = "You can only set targets for your own part of the company.";
    public const string PastMonthMessage = "A target can't be changed for a past month.";
    public const string MonthMessage = "Choose a month.";
    public const string AmountMessage = "Enter a target of ₹0 or more, to the paisa.";
    public const string SettingsMessage =
        "Enter multiples above 0, to two decimals, rising from building to the target to excellent.";
    public const string TeamNotFoundMessage = "This team doesn't exist or isn't in your part of the company.";
    public const string PodNotFoundMessage = "This pod doesn't exist or isn't in your part of the company.";

    public static IEndpointRouteBuilder MapTargetEndpoints(this IEndpointRouteBuilder app)
    {
        var targets = app.MapGroup("/api/targets");
        targets.MapGet("/", GetAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        targets.MapPut("/pods/{podId:guid}/override", SetPodOverrideAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        targets.MapPut("/teams/{teamId:guid}/override", SetTeamOverrideAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        targets.MapPut("/teams/{teamId:guid}/settings", ChangeSettingsAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        return app;
    }

    /// <summary>AC-11.</summary>
    public static string NoPodPayMessage(string pod, MonthKey month) =>
        $"{pod} has no Pod Pay in {month.Label}, so its target is ₹0. Set an override or check the roster.";

    private static async Task<(Team? Team, IResult? Problem)> FindTeamToSetAsync(
        TargetRequest context, Guid teamId, CancellationToken cancellationToken)
    {
        var access = await context.AccessAsync(cancellationToken);
        var team = await context.Database.Teams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null || !access.CanViewTeam(team.Id))
        {
            return (null, ProblemResponses.NotFound(TeamNotFoundMessage));
        }

        return access.CanSetTeam(team.Id) ? (team, null) : (null, ProblemResponses.Forbidden(ScopeDeniedMessage));
    }

    private static TargetSettingsChange ToDomain(TeamTargetSettings row) =>
        new(MonthKey.FromFirstDay(row.FromMonth), new TargetSettings(row.TargetMultiple, row.BuildingFrom, row.ExcellentFrom));

    private static object Snapshot(string team, MonthKey fromMonth, TargetSettings settings) => new
    {
        Team = team,
        FromMonth = fromMonth.ToString(),
        settings.Multiple,
        settings.BuildingFrom,
        settings.ExcellentFrom,
    };
}