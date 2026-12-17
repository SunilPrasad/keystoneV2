using App.Domain.Common;
using App.Domain.Home;
using App.Domain.Organisation;
using App.Domain.Plan;
using App.Domain.Settings;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Home;

// REQ-HOME-001 sections 1 to 5: the team's net brokerage against its target, for the financial year that holds the
// reporting month. "Closed" months are the year's months before the reporting month.
public static partial class HomeEndpoints
{
    private static async Task<BrokerageResponse> BrokerageAsync(BrokerageQuery query, CancellationToken cancellationToken)
    {
        var reporting = query.ReportingMonth;
        var year = FinancialYear.For(reporting.FirstDay, query.Calendar.FinancialYearStartMonth);
        var targets = await query.Targets.ForMonthsAsync(query.TeamId, year.FirstMonth, year.LastMonth, cancellationToken);

        // AC-1, AC-6: net brokerage by deal-done month. The run-rate may look back past the start of the year.
        var since = year.FirstMonth.AddMonths(-12).FirstDay;
        var until = reporting.LastDay;
        var byMonth = (await query.Database.Deals.AsNoTracking()
                .Where(deal => deal.TeamId == query.TeamId && deal.DealDate >= since && deal.DealDate <= until)
                .GroupBy(deal => new { deal.DealDate.Year, deal.DealDate.Month })
                .Select(group => new { group.Key.Year, group.Key.Month, Net = group.Sum(deal => deal.Net), Deals = group.Count() })
                .ToListAsync(cancellationToken))
            .Select(row => new MonthBrokerage(new MonthKey(row.Year, row.Month), row.Net, row.Deals))
            .ToDictionary(row => row.Month);
        MonthBrokerage Actual(MonthKey month) => byMonth.TryGetValue(month, out var row) ? row : new MonthBrokerage(month, 0m, 0);

        // Sections 3 to 5: month by month, and running totals for the cumulative chart.
        var months = new List<BrokerageMonthResponse>();
        decimal cumulativeTarget = 0m, cumulativeThreshold = 0m, cumulativeExcellent = 0m, cumulativeNet = 0m;
        foreach (var target in targets)
        {
            var zones = PodTarget.Zones(target.TeamUsed, target.Settings);
            cumulativeTarget += zones.TargetFrom;
            cumulativeThreshold += zones.BuildingFrom;
            cumulativeExcellent += zones.ExcellentFrom;
            var reported = target.Month <= reporting;
            var actual = Actual(target.Month);
            cumulativeNet += reported ? actual.Net : 0m;
            months.Add(new BrokerageMonthResponse(
                target.Month.ToString(),
                query.ShowPodPay ? target.Pods.Sum(pod => pod.PodPay) : null,
                zones.TargetFrom,
                zones.BuildingFrom,
                zones.ExcellentFrom,
                reported ? actual.Net : null,
                reported ? actual.Net - zones.TargetFrom : null,
                reported ? BrokerageRules.Percent(actual.Net, zones.TargetFrom) : null,
                reported ? actual.Deals : null,
                reported && zones.TargetFrom > 0m ? BrokerageRules.Zone(actual.Net, zones) : null,
                cumulativeTarget,
                cumulativeThreshold,
                cumulativeExcellent,
                reported ? cumulativeNet : null));
        }

        // Section 1: the reporting month runs to today; a past month is complete.
        var thisMonth = targets.Single(target => target.Month == reporting);
        var monthTarget = thisMonth.TeamUsed;
        var weeklyOff = await WeeklyOffAsync(query, cancellationToken);
        var daysInMonth = WorkingDays.InMonth(reporting, weeklyOff);
        var daysDone = WorkingDays.UpTo(reporting, reporting == query.Calendar.CurrentMonth ? query.Calendar.Today : reporting.LastDay, weeklyOff);
        var pace = BrokerageRules.PaceTarget(monthTarget, daysDone, daysInMonth);
        var monthNet = Actual(reporting).Net;

        var closed = months.Where(row => MonthKey.Parse(row.Month) < reporting).ToList();
        var closedNet = closed.Sum(row => row.Net ?? 0m);
        var closedTarget = closed.Sum(row => row.Target);
        var ytdTarget = closedTarget + pace;
        var ytdDone = closedNet + monthNet;
        var tillDate = new TillDateResponse(
            monthTarget,
            daysDone,
            daysInMonth,
            weeklyOff,
            pace,
            monthNet,
            BrokerageRules.Percent(monthNet, pace),
            monthNet - pace,
            ytdTarget,
            closed.FirstOrDefault()?.Month,
            closed.LastOrDefault()?.Month,
            ytdDone,
            BrokerageRules.Percent(ytdDone, ytdTarget),
            ytdDone - ytdTarget);

        // Section 2: the tiles.
        var stillNeeded = BrokerageRules.StillNeeded(monthTarget, monthNet);
        var yearTarget = months.Sum(row => row.Target);
        var monthsLeft = months.Count - closed.Count;
        var required = BrokerageRules.RequiredRunRate(yearTarget, closedNet, monthsLeft);
        var current = BrokerageRules.CurrentRunRate(byMonth.Values.Where(row => row.Month < reporting));
        var tiles = new BrokerageTilesResponse(
            monthNet,
            BrokerageRules.Percent(monthNet, monthTarget),
            monthTarget > 0m ? BrokerageRules.Zone(monthNet, PodTarget.Zones(monthTarget, thisMonth.Settings)) : null,
            stillNeeded,
            BrokerageRules.DealsNeeded(stillNeeded, thisMonth.Settings.PlanningNetPerDeal),
            thisMonth.Settings.PlanningNetPerDeal,
            daysInMonth - daysDone,
            closedNet,
            closedTarget,
            closedNet - closedTarget,
            yearTarget,
            monthsLeft,
            required,
            current,
            required > (current ?? 0m),
            BrokerageRules.Landing(closedNet, current, monthsLeft));

        var reportedMonths = months.Where(row => row.Net is not null).ToList();
        var total = new BrokerageTotalResponse(
            query.ShowPodPay ? months.Sum(row => row.PodPay ?? 0m) : null,
            yearTarget,
            ytdDone,
            ytdDone - yearTarget,
            BrokerageRules.Percent(ytdDone, yearTarget),
            reportedMonths.Sum(row => row.Rented ?? 0));

        return new BrokerageResponse(year.Label, tillDate, tiles, months, total, await DealMixAsync(query, cancellationToken));
    }

    /// <summary>AC-4: the team's weekly off day in the reporting month; null when it has none.</summary>
    private static async Task<DayOfWeek?> WeeklyOffAsync(BrokerageQuery query, CancellationToken cancellationToken)
    {
        var teamChanges = await query.Database.TeamWeeklyOff.AsNoTracking()
            .Where(row => row.TeamId == query.TeamId)
            .Select(row => new { row.FromMonth, row.Choice, row.DayOfWeek })
            .ToListAsync(cancellationToken);
        var companyChanges = await query.Database.CompanyWeeklyOff.AsNoTracking()
            .Select(row => new { row.FromMonth, row.DayOfWeek })
            .ToListAsync(cancellationToken);
        return TeamWeeklyOffSchedule.DayFor(
            query.ReportingMonth,
            teamChanges.Select(row => new TeamWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek)),
            companyChanges.Select(row => new WeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.DayOfWeek)));
    }
}