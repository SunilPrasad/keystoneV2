using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Plan;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Targets;

/// <summary>One pod's target for one month (REQ-PLAN-001 AC-1 to AC-3, AC-7).</summary>
public sealed record PodMonthTarget(
    Guid PodId,
    string PodName,
    string? AsmName,
    decimal PodPay,
    decimal Computed,
    decimal? Override,
    decimal Used,
    TargetZones Zones);

/// <summary>A team's targets for one month: each pod's, the team's (AC-4) and the settings in force (AC-6).</summary>
public sealed record TeamMonthTarget(
    MonthKey Month,
    TargetSettings Settings,
    TargetSettingsChange? SettingsChange,
    IReadOnlyList<PodMonthTarget> Pods,
    decimal TeamComputed,
    decimal? TeamOverride,
    decimal TeamUsed);

/// <summary>
/// Works out a team's pod and team targets from the roster, the overrides and the team's target settings, for the
/// Plan, Deals and Home features. Reads only; the rules are in <see cref="PodTarget"/>.
/// </summary>
public sealed class TeamTargets(KeystoneDbContext database)
{
    /// <summary>Every target-settings change the team has made, oldest first.</summary>
    public async Task<IReadOnlyList<TargetSettingsChange>> SettingsChangesAsync(Guid teamId, CancellationToken cancellationToken) =>
        (await database.TeamTargetSettings.AsNoTracking().Where(row => row.TeamId == teamId).OrderBy(row => row.FromMonth).ToListAsync(cancellationToken))
            .Select(ToDomain)
            .ToList();

    public async Task<TeamMonthTarget> ForMonthAsync(Guid teamId, MonthKey month, CancellationToken cancellationToken) =>
        (await ForMonthsAsync(teamId, month, month, cancellationToken))[0];

    /// <summary>The team's targets for each month from <paramref name="first"/> to <paramref name="last"/>, in order.</summary>
    public async Task<IReadOnlyList<TeamMonthTarget>> ForMonthsAsync(
        Guid teamId, MonthKey first, MonthKey last, CancellationToken cancellationToken)
    {
        var firstDay = first.FirstDay;
        var lastDay = last.FirstDay;
        var pods = await database.Pods.AsNoTracking()
            .Where(pod => pod.TeamId == teamId)
            .OrderBy(pod => pod.Name)
            .Select(pod => new { pod.Id, pod.Name })
            .ToListAsync(cancellationToken);
        var lines = await database.Roster.AsNoTracking()
            .Where(line => line.TeamId == teamId && line.PodId != null
                && line.FromMonth <= lastDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Join(database.Members, line => line.MemberId, member => member.Id, (line, member) => new
            {
                line.PodId,
                line.Position,
                line.FixedPay,
                line.InPodPay,
                line.FromMonth,
                line.UntilMonth,
                member.Name,
            })
            .ToListAsync(cancellationToken);
        var overrides = await database.TargetOverrides.AsNoTracking()
            .Where(row => row.TeamId == teamId && row.Month >= firstDay && row.Month <= lastDay)
            .Select(row => new { row.PodId, row.Month, row.Amount })
            .ToListAsync(cancellationToken);
        var changes = await SettingsChangesAsync(teamId, cancellationToken);

        var months = new List<TeamMonthTarget>();
        for (var month = first; month <= last; month = month.AddMonths(1))
        {
            var day = month.FirstDay;
            var settings = PodTarget.SettingsFor(month, changes);
            var monthLines = lines.Where(line => line.FromMonth <= day && (line.UntilMonth == null || line.UntilMonth >= day)).ToList();
            var podTargets = pods.Select(pod =>
            {
                var podLines = monthLines.Where(line => line.PodId == pod.Id).ToList();
                var podPay = PodPay.For(podLines.Select(line => new PodPayLine(line.Position, line.FixedPay, line.InPodPay)));
                var computed = PodTarget.Computed(podPay, settings);
                var podOverride = overrides.SingleOrDefault(row => row.PodId == pod.Id && row.Month == day)?.Amount;
                var used = PodTarget.Used(computed, podOverride);
                return new PodMonthTarget(
                    pod.Id,
                    pod.Name,
                    podLines.FirstOrDefault(line => line.Position == Position.Manager)?.Name,
                    podPay,
                    computed,
                    podOverride,
                    used,
                    PodTarget.Zones(used, settings));
            }).ToList();

            var teamOverride = overrides.SingleOrDefault(row => row.PodId == null && row.Month == day)?.Amount;
            var podTargetsUsed = podTargets.Select(pod => pod.Used).ToList();
            months.Add(new TeamMonthTarget(
                month,
                settings,
                PodTarget.ChangeFor(month, changes),
                podTargets,
                podTargetsUsed.Sum(),
                teamOverride,
                PodTarget.TeamUsed(podTargetsUsed, teamOverride)));
        }

        return months;
    }

    /// <summary>A stored settings change as the domain reads it.</summary>
    public static TargetSettingsChange ToDomain(TeamTargetSettings row) =>
        new(MonthKey.FromFirstDay(row.FromMonth), new TargetSettings(row.TargetMultiple, row.BuildingFrom, row.ExcellentFrom, row.PlanningNetPerDeal));
}