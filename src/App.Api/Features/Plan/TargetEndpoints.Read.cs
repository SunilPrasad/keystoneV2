using App.Api.Platform.Errors;
using App.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

// REQ-PLAN-001: read one team's targets for a month.
public static partial class TargetEndpoints
{
    private static async Task<IResult> GetAsync(
        string? teamId,
        string? month,
        TargetRequest context,
        CancellationToken cancellationToken)
    {
        var currentMonth = await context.MonthAsync(cancellationToken);
        var wanted = currentMonth;
        if (!string.IsNullOrWhiteSpace(month) && !MonthKey.TryParse(month, out wanted))
        {
            return ProblemResponses.Validation("month", MonthMessage);
        }

        Guid? team = null;
        if (!string.IsNullOrWhiteSpace(teamId))
        {
            if (!Guid.TryParse(teamId, out var parsed))
            {
                return ProblemResponses.NotFound(TeamNotFoundMessage);
            }

            team = parsed;
        }

        var response = await ReadAsync(context, team, wanted, cancellationToken);
        return response is null ? ProblemResponses.NotFound(TeamNotFoundMessage) : Results.Ok(response);
    }

    /// <summary>The screen for one team and month, or null when the team isn't one the viewer may see.</summary>
    private static async Task<TargetsResponse?> ReadAsync(
        TargetRequest context, Guid? teamId, MonthKey month, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var currentMonth = await context.MonthAsync(cancellationToken);
        var editable = month >= currentMonth;

        var teams = await database.Teams.AsNoTracking().OrderBy(team => team.Name).Select(team => new { team.Id, team.Name }).ToListAsync(cancellationToken);
        var pods = await database.Pods.AsNoTracking().Select(pod => new { pod.Id, pod.TeamId }).ToListAsync(cancellationToken);
        var visibleTeams = teams
            .Where(team => access.CanViewTeam(team.Id) || pods.Any(pod => pod.TeamId == team.Id && access.CanViewPod(team.Id, pod.Id)))
            .Select(team => new TargetTeamOption(team.Id, team.Name))
            .ToList();

        var chosen = teamId is { } id ? visibleTeams.SingleOrDefault(team => team.Id == id) : visibleTeams.FirstOrDefault();
        if (chosen is null)
        {
            return teamId is null
                ? new TargetsResponse(currentMonth.ToString(), month.ToString(), editable, visibleTeams, null, null, null, [])
                : null;
        }

        var target = await context.Targets.ForMonthAsync(chosen.Id, month, cancellationToken);
        var changes = await context.Targets.SettingsChangesAsync(chosen.Id, cancellationToken);
        var rows = target.Pods
            .Where(pod => access.CanViewPod(chosen.Id, pod.PodId))
            .Select(pod => new PodTargetResponse(
                pod.PodId,
                pod.PodName,
                pod.AsmName,
                access.CanViewPodPay(chosen.Id, pod.PodId) ? pod.PodPay : null,
                pod.Computed,
                pod.Override,
                pod.Used,
                pod.Zones,
                editable && access.CanSetPod(chosen.Id, pod.PodId),
                pod.PodPay == 0m && pod.Override is null ? [NoPodPayMessage(pod.PodName, month)] : []))
            .ToList();

        var teamTarget = access.CanViewTeam(chosen.Id)
            ? new TeamTargetResponse(target.TeamComputed, target.TeamOverride, target.TeamUsed, editable && access.CanSetTeam(chosen.Id))
            : null;

        var settingsResponse = new TargetSettingsResponse(
            target.Settings.Multiple,
            target.Settings.BuildingFrom,
            target.Settings.ExcellentFrom,
            target.Settings.PlanningNetPerDeal,
            target.SettingsChange?.FromMonth.ToString(),
            access.CanSetTeam(chosen.Id),
            [.. changes.Where(change => change.FromMonth > month).Select(change =>
                new TargetSettingsChangeResponse(
                    change.FromMonth.ToString(), change.Settings.Multiple, change.Settings.BuildingFrom, change.Settings.ExcellentFrom, change.Settings.PlanningNetPerDeal))]);

        return new TargetsResponse(currentMonth.ToString(), month.ToString(), editable, visibleTeams, chosen.Id, teamTarget, settingsResponse, rows);
    }
}