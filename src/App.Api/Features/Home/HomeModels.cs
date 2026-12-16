using App.Domain.Deals;
using App.Domain.Home;

namespace App.Api.Features.Home;

/// <summary>
/// Team Home for one team and reporting month (REQ-HOME-001). Months are "yyyy-MM", money in rupees. Every figure is
/// worked out here; the screen only shows them. <see cref="Brokerage"/> is null when the viewer sees no team.
/// </summary>
public sealed record HomeResponse(
    string CurrentMonth,
    string Month,
    IReadOnlyList<string> Months,
    IReadOnlyList<HomeTeamOption> Teams,
    Guid? TeamId,
    BrokerageResponse? Brokerage);

public sealed record HomeTeamOption(Guid Id, string Name);

/// <summary>The team's brokerage against target for the financial year that holds the reporting month.</summary>
public sealed record BrokerageResponse(
    string FinancialYear,
    TillDateResponse TillDate,
    BrokerageTilesResponse Tiles,
    IReadOnlyList<BrokerageMonthResponse> Months,
    BrokerageTotalResponse Total,
    DealMixResponse DealMix);

/// <summary>
/// Section 1, the till-date card. "Closed" months are the financial year's months before the reporting month;
/// ClosedFrom and ClosedThrough are null in the year's first month.
/// </summary>
public sealed record TillDateResponse(
    decimal MonthTarget,
    int WorkingDaysDone,
    int WorkingDaysInMonth,
    DayOfWeek? WeeklyOff,
    decimal PaceTarget,
    decimal MtdDone,
    int? MtdPercentOfPace,
    decimal MtdPending,
    decimal YtdTarget,
    string? ClosedFrom,
    string? ClosedThrough,
    decimal YtdDone,
    int? YtdPercent,
    decimal YtdPending);

/// <summary>Section 2, the tiles. The zone is null when the month's target is ₹0.</summary>
public sealed record BrokerageTilesResponse(
    decimal MonthNet,
    int? MonthPercentOfTarget,
    BrokerageZone? Zone,
    decimal StillNeeded,
    int DealsNeeded,
    decimal PlanningNetPerDeal,
    int WorkingDaysLeft,
    decimal ClosedNet,
    decimal ClosedTarget,
    decimal ClosedVariance,
    decimal YearTarget,
    int MonthsLeft,
    decimal RequiredRunRate,
    decimal? CurrentRunRate,
    bool RequiredAboveCurrent,
    decimal? Landing);

/// <summary>
/// Sections 3 to 5: one month of the financial year. Net, variance, percent, rented and zone are null for months
/// after the reporting month; the zone is also null when the target is ₹0. Pod Pay is null when the viewer may not see pay.
/// </summary>
public sealed record BrokerageMonthResponse(
    string Month,
    decimal? PodPay,
    decimal Target,
    decimal Threshold,
    decimal Excellent,
    decimal? Net,
    decimal? Variance,
    int? Percent,
    int? Rented,
    BrokerageZone? Zone,
    decimal CumulativeTarget,
    decimal CumulativeThreshold,
    decimal CumulativeExcellent,
    decimal? CumulativeNet);

/// <summary>Section 5, the FY total row: the full year's target against net brokerage so far.</summary>
public sealed record BrokerageTotalResponse(decimal? PodPay, decimal Target, decimal Net, decimal Variance, int? Percent, int Rented);

/// <summary>Section 6, the reporting month's deals by type. The margin given away on Release deals is gross − net.</summary>
public sealed record DealMixResponse(
    IReadOnlyList<DealMixRow> Types,
    DealMixRow All,
    int ReleaseDeals,
    decimal ReleaseMarginGivenAway);

/// <summary>One type of deal; Type is null on the All row.</summary>
public sealed record DealMixRow(DealType? Type, string Label, int Deals, decimal Net, decimal? AverageNet);