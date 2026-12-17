using App.Api.Platform.Errors;
using App.Api.Platform.Targets;
using App.Domain.Common;
using App.Domain.Plan;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

// REQ-PLAN-001: set or clear a pod or team override, and change a team's target settings.
public static partial class TargetEndpoints
{
    private static async Task<IResult> SetPodOverrideAsync(
        Guid podId, TargetOverrideRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var pod = await database.Pods.AsNoTracking().SingleOrDefaultAsync(row => row.Id == podId, cancellationToken);
        if (pod is null || !access.CanViewPod(pod.TeamId, pod.Id))
        {
            return ProblemResponses.NotFound(PodNotFoundMessage);
        }

        if (!access.CanSetPod(pod.TeamId, pod.Id))
        {
            return ProblemResponses.Forbidden(ScopeDeniedMessage);
        }

        return await SetOverrideAsync(context, pod.TeamId, pod.Id, "pod", pod.Name, request, cancellationToken);
    }

    private static async Task<IResult> SetTeamOverrideAsync(
        Guid teamId, TargetOverrideRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var (team, problem) = await FindTeamToSetAsync(context, teamId, cancellationToken);
        return problem ?? await SetOverrideAsync(context, team!.Id, null, "team", team.Name, request, cancellationToken);
    }

    /// <summary>AC-3, AC-4, AC-5, AC-12: set or clear one override for this month or later.</summary>
    private static async Task<IResult> SetOverrideAsync(
        TargetRequest context,
        Guid teamId,
        Guid? podId,
        string entityType,
        string name,
        TargetOverrideRequest request,
        CancellationToken cancellationToken)
    {
        if (!MonthKey.TryParse(request.Month, out var month))
        {
            return ProblemResponses.Validation("month", MonthMessage);
        }

        if (month < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("month", PastMonthMessage);
        }

        if (request.Amount is { } amount && !PodTarget.IsValidAmount(amount))
        {
            return ProblemResponses.Validation("amount", AmountMessage);
        }

        var database = context.Database;
        var firstDay = month.FirstDay;
        var existing = await database.TargetOverrides
            .SingleOrDefaultAsync(row => row.TeamId == teamId && row.PodId == podId && row.Month == firstDay, cancellationToken);
        if (existing?.Amount == request.Amount)
        {
            return Results.Ok(await ReadAsync(context, teamId, month, cancellationToken));
        }

        if (request.Amount is not { } newAmount)
        {
            database.TargetOverrides.Remove(existing!);
        }
        else if (existing is null)
        {
            database.TargetOverrides.Add(new TargetOverride { Id = Guid.NewGuid(), TeamId = teamId, PodId = podId, Month = firstDay, Amount = newAmount });
        }
        else
        {
            existing.Amount = newAmount;
        }

        context.Audit.Add(
            "target.override_changed",
            entityType,
            podId ?? teamId,
            new { Name = name, Month = month.ToString(), Override = existing?.Amount },
            new { Name = name, Month = month.ToString(), Override = request.Amount });
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, teamId, month, cancellationToken));
    }

    /// <summary>AC-6, AC-12: change the team's settings from a month on; a second change for the same month replaces it.</summary>
    private static async Task<IResult> ChangeSettingsAsync(
        Guid teamId, TargetSettingsRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var (team, problem) = await FindTeamToSetAsync(context, teamId, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (!MonthKey.TryParse(request.FromMonth, out var fromMonth))
        {
            return ProblemResponses.Validation("fromMonth", MonthMessage);
        }

        if (fromMonth < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("fromMonth", PastMonthMessage);
        }

        var database = context.Database;
        var rows = await database.TeamTargetSettings.Where(row => row.TeamId == teamId).ToListAsync(cancellationToken);
        var before = PodTarget.SettingsFor(fromMonth, rows.Select(TeamTargets.ToDomain));
        var wanted = new TargetSettings(
            request.TargetMultiple, request.BuildingFrom, request.ExcellentFrom, request.PlanningNetPerDeal ?? before.PlanningNetPerDeal);
        if (!PodTarget.IsValidPlanningNetPerDeal(wanted.PlanningNetPerDeal))
        {
            return ProblemResponses.Validation("planningNetPerDeal", PlanningNetMessage);
        }

        if (!PodTarget.IsValid(wanted))
        {
            return ProblemResponses.Validation("targetMultiple", SettingsMessage);
        }
        if (before == wanted)
        {
            return Results.Ok(await ReadAsync(context, teamId, fromMonth, cancellationToken));
        }

        var existing = rows.SingleOrDefault(row => row.FromMonth == fromMonth.FirstDay);
        if (existing is null)
        {
            existing = new TeamTargetSettings { TeamId = teamId, FromMonth = fromMonth.FirstDay };
            database.TeamTargetSettings.Add(existing);
        }

        existing.TargetMultiple = wanted.Multiple;
        existing.BuildingFrom = wanted.BuildingFrom;
        existing.ExcellentFrom = wanted.ExcellentFrom;
        existing.PlanningNetPerDeal = wanted.PlanningNetPerDeal;
        context.Audit.Add("target.settings_changed", "team", teamId, Snapshot(team!.Name, fromMonth, before), Snapshot(team.Name, fromMonth, wanted));
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, teamId, fromMonth, cancellationToken));
    }
}