using App.Domain.Deals;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Home;

// REQ-HOME-001 section 6: the reporting month's deals by type.
public static partial class HomeEndpoints
{
    private const string AllDealsLabel = "All";

    private static async Task<DealMixResponse> DealMixAsync(BrokerageQuery query, CancellationToken cancellationToken)
    {
        var firstDay = query.ReportingMonth.FirstDay;
        var lastDay = query.ReportingMonth.LastDay;
        var byType = await query.Database.Deals.AsNoTracking()
            .Where(deal => deal.TeamId == query.TeamId && deal.DealDate >= firstDay && deal.DealDate <= lastDay)
            .GroupBy(deal => deal.Type)
            .Select(group => new { Type = group.Key, Deals = group.Count(), Net = group.Sum(deal => deal.Net), Gross = group.Sum(deal => deal.Gross) })
            .ToListAsync(cancellationToken);

        var types = byType
            .OrderBy(row => row.Type)
            .Select(row => Row(row.Type, DealRules.Label(row.Type), row.Deals, row.Net))
            .ToList();
        var release = byType.SingleOrDefault(row => row.Type == DealType.Release);
        return new DealMixResponse(
            types,
            Row(null, AllDealsLabel, byType.Sum(row => row.Deals), byType.Sum(row => row.Net)),
            release?.Deals ?? 0,
            release is null ? 0m : release.Gross - release.Net);
    }

    private static DealMixRow Row(DealType? type, string label, int deals, decimal net) =>
        new(type, label, deals, net, deals == 0 ? null : decimal.Round(net / deals, 2, MidpointRounding.AwayFromZero));
}