using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Domain.Common;
using App.Domain.Deals;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Deals;

// REQ-DEAL-001: the Deals page for one team and month.
public static partial class DealEndpoints
{
    private static async Task<IResult> GetAsync(string? teamId, string? month, DealRequestContext context, CancellationToken cancellationToken)
    {
        var calendar = await context.CalendarAsync(cancellationToken);
        var wanted = calendar.CurrentMonth;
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

    /// <summary>The page for one team and month, or null when the team isn't one the viewer may see.</summary>
    private static async Task<DealsResponse?> ReadAsync(DealRequestContext context, Guid? teamId, MonthKey month, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var calendar = await context.CalendarAsync(cancellationToken);
        var editable = month == calendar.CurrentMonth;

        var teams = await database.Teams.AsNoTracking().OrderBy(team => team.Name).Select(team => new { team.Id, team.Name }).ToListAsync(cancellationToken);
        var pods = await database.Pods.AsNoTracking().OrderBy(pod => pod.Name).Select(pod => new { pod.Id, pod.TeamId, pod.Name }).ToListAsync(cancellationToken);
        var visibleTeams = teams
            .Where(team => pods.Any(pod => pod.TeamId == team.Id && access.CanSeePod(team.Id, pod.Id)))
            .Select(team => new DealTeamOption(team.Id, team.Name))
            .ToList();

        var chosen = teamId is { } id ? visibleTeams.SingleOrDefault(team => team.Id == id) : visibleTeams.FirstOrDefault();
        if (chosen is null)
        {
            return teamId is null
                ? new DealsResponse(calendar.CurrentMonth.ToString(), month.ToString(), editable, visibleTeams, null, new DealTotalsResponse(0m, 0, null), [], [], null)
                : null;
        }

        var teamPods = pods.Where(pod => pod.TeamId == chosen.Id).ToList();
        var visiblePods = teamPods.Where(pod => access.CanSeePod(chosen.Id, pod.Id)).ToList();
        var visiblePodIds = visiblePods.Select(pod => pod.Id).ToList();
        var firstDay = month.FirstDay;
        var lastDay = month.LastDay;
        var deals = await database.Deals.AsNoTracking()
            .Where(deal => deal.TeamId == chosen.Id && deal.DealDate >= firstDay && deal.DealDate <= lastDay && visiblePodIds.Contains(deal.PodId))
            .OrderByDescending(deal => deal.DealDate).ThenByDescending(deal => deal.CreatedAt)
            .ToListAsync(cancellationToken);
        deals = [.. deals.Where(deal => access.CanSee(deal.ClosedByMemberId, deal.TeamId, deal.PodId))];
        var peopleIds = deals.Select(deal => deal.ClosedByMemberId)
            .Concat(deals.Where(deal => deal.CoordinatorMemberId != null).Select(deal => deal.CoordinatorMemberId!.Value))
            .Distinct()
            .ToList();
        var names = await database.Members.AsNoTracking().IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter])
            .Where(member => peopleIds.Contains(member.Id))
            .ToDictionaryAsync(member => member.Id, member => member.Name, cancellationToken);
        var podNames = teamPods.ToDictionary(pod => pod.Id, pod => pod.Name);

        var rows = deals.Select(deal => new DealResponse(
            deal.Id,
            deal.DealDate,
            deal.Property,
            deal.Renter,
            deal.Type,
            DealRules.Label(deal.Type),
            deal.Gross,
            deal.SharePercent,
            deal.Net,
            deal.ClosedByMemberId,
            names.GetValueOrDefault(deal.ClosedByMemberId, ""),
            deal.PodId,
            podNames[deal.PodId],
            deal.CoordinatorMemberId,
            deal.CoordinatorMemberId is { } coordinator ? names.GetValueOrDefault(coordinator) : null,
            editable && access.CanChange(deal.ClosedByMemberId, deal.TeamId, deal.PodId))).ToList();

        var target = await context.Targets.ForMonthAsync(chosen.Id, month, cancellationToken);
        var podRows = visiblePods.Select(pod =>
        {
            var podDeals = deals.Where(deal => deal.PodId == pod.Id).ToList();
            var podTarget = target.Pods.Single(row => row.PodId == pod.Id).Used;
            return new PodDealsResponse(pod.Id, pod.Name, podDeals.Sum(deal => deal.Net), podDeals.Count, podTarget);
        }).ToList();

        var net = deals.Sum(deal => deal.Net);
        var totals = new DealTotalsResponse(net, deals.Count, deals.Count == 0 ? null : decimal.Round(net / deals.Count, 2, MidpointRounding.AwayFromZero));
        var loggablePodIds = teamPods.Where(pod => access.CanLogInPod(chosen.Id, pod.Id)).Select(pod => pod.Id).ToList();
        var form = editable && loggablePodIds.Count > 0
            ? await FormAsync(context, access, chosen.Id, loggablePodIds, podNames, month, calendar.Today, cancellationToken)
            : null;

        return new DealsResponse(calendar.CurrentMonth.ToString(), month.ToString(), editable, visibleTeams, chosen.Id, totals, podRows, rows, form);
    }

    /// <summary>
    /// Whose deal can be anyone in a pod this month with "Close deals" from one of their roles, whom the viewer may log
    /// for (REQ-SETUP-004 AC-10); anyone in the team can coordinate (REQ-SETUP-008 AC-6).
    /// </summary>
    private static async Task<DealFormOptions> FormAsync(
        DealRequestContext context,
        DealAccess access,
        Guid teamId,
        IReadOnlyList<Guid> loggablePodIds,
        Dictionary<Guid, string> podNames,
        MonthKey month,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var firstDay = month.FirstDay;
        var lines = await context.Database.Roster.AsNoTracking()
            .Where(line => line.TeamId == teamId && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Join(context.Database.Members, line => line.MemberId, member => member.Id, (line, member) => new
            {
                line.MemberId,
                line.PodId,
                member.Name,
                Designation = context.Database.Designations.Where(designation => designation.Id == member.DesignationId)
                    .Select(designation => designation.Name)
                    .FirstOrDefault(),
            })
            .OrderBy(line => line.Name)
            .ToListAsync(cancellationToken);

        var canClose = await PermissionHolders.MemberIdsAsync(context.Database, PermissionCodes.DealsClose, cancellationToken);
        var closers = lines
            .Where(line => line.PodId is { } pod && loggablePodIds.Contains(pod) && canClose.Contains(line.MemberId)
                && access.CanLogFor(line.MemberId, teamId, pod))
            .Select(line => new DealPersonOption(line.MemberId, line.Name, podNames[line.PodId!.Value], line.Designation))
            .ToList();
        // REQ-SETUP-008 AC-6: anyone in the closer's team can coordinate; the designation tells them apart.
        var coordinators = lines
            .Select(line => new DealPersonOption(
                line.MemberId, line.Name, line.PodId is { } pod && podNames.TryGetValue(pod, out var name) ? name : null, line.Designation))
            .ToList();
        return new DealFormOptions(firstDay.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), Types, closers, coordinators);
    }
}