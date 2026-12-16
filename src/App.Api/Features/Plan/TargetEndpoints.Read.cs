using App.Api.Platform.Errors;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Plan;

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
        var pods = await database.Pods.AsNoTracking().OrderBy(pod => pod.Name).Select(pod => new { pod.Id, pod.TeamId, pod.Name }).ToListAsync(cancellationToken);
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

        var firstDay = month.FirstDay;
        var lines = await database.Roster.AsNoTracking()
            .Where(line => line.TeamId == chosen.Id && line.PodId != null
                && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Join(database.Members, line => line.MemberId, member => member.Id, (line, member) => new
            {
                line.PodId,
                line.Position,
                line.FixedPay,
                line.InPodPay,
                member.Name,
            })
            .ToListAsync(cancellationToken);
        var changes = (await database.TeamTargetSettings.AsNoTracking().Where(row => row.TeamId == chosen.Id).ToListAsync(cancellationToken))
            .Select(ToDomain)
            .ToList();
        var overrides = await database.TargetOverrides.AsNoTracking()
            .Where(row => row.TeamId == chosen.Id && row.Month == firstDay)
            .Select(row => new { row.PodId, row.Amount })
            .ToListAsync(cancellationToken);

        var settings = PodTarget.SettingsFor(month, changes);
        var inForce = PodTarget.ChangeFor(month, changes);
        var rows = new List<PodTargetResponse>();
        var podTargetsUsed = new List<decimal>();
        foreach (var pod in pods.Where(pod => pod.TeamId == chosen.Id))
        {
            var podLines = lines.Where(line => line.PodId == pod.Id).ToList();
            var podPay = PodPay.For(podLines.Select(line => new PodPayLine(line.Position, line.FixedPay, line.InPodPay)));
            var computed = PodTarget.Computed(podPay, settings);
            var podOverride = overrides.SingleOrDefault(row => row.PodId == pod.Id)?.Amount;
            var used = PodTarget.Used(computed, podOverride);
            podTargetsUsed.Add(used);
            if (!access.CanViewPod(chosen.Id, pod.Id))
            {
                continue;
            }

            rows.Add(new PodTargetResponse(
                pod.Id,
                pod.Name,
                podLines.FirstOrDefault(line => line.Position == Position.Manager)?.Name,
                access.CanViewPodPay(chosen.Id, pod.Id) ? podPay : null,
                computed,
                podOverride,
                used,
                PodTarget.Zones(used, settings),
                editable && access.CanSetPod(chosen.Id, pod.Id),
                podPay == 0m && podOverride is null ? [NoPodPayMessage(pod.Name, month)] : []));
        }

        TeamTargetResponse? teamTarget = null;
        if (access.CanViewTeam(chosen.Id))
        {
            var teamOverride = overrides.SingleOrDefault(row => row.PodId == null)?.Amount;
            teamTarget = new TeamTargetResponse(
                podTargetsUsed.Sum(), teamOverride, PodTarget.TeamUsed(podTargetsUsed, teamOverride), editable && access.CanSetTeam(chosen.Id));
        }

        var settingsResponse = new TargetSettingsResponse(
            settings.Multiple,
            settings.BuildingFrom,
            settings.ExcellentFrom,
            inForce?.FromMonth.ToString(),
            access.CanSetTeam(chosen.Id),
            [.. changes.Where(change => change.FromMonth > month).OrderBy(change => change.FromMonth).Select(change =>
                new TargetSettingsChangeResponse(change.FromMonth.ToString(), change.Settings.Multiple, change.Settings.BuildingFrom, change.Settings.ExcellentFrom))]);

        return new TargetsResponse(currentMonth.ToString(), month.ToString(), editable, visibleTeams, chosen.Id, teamTarget, settingsResponse, rows);
    }
}