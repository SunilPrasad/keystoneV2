using App.Domain.Common;
using App.Domain.Plan;

namespace App.Domain.Home;

/// <summary>Where a month's net brokerage sits against its target (REQ-HOME-001 AC-3).</summary>
public enum BrokerageZone
{
    /// <summary>Below the threshold: no incentive.</summary>
    Poor,

    /// <summary>From the threshold up to the target.</summary>
    Building,

    /// <summary>From the target up to excellent.</summary>
    Target,

    /// <summary>From excellent.</summary>
    Excellent,
}

/// <summary>One month's net brokerage and number of deals, for the run-rate.</summary>
public readonly record struct MonthBrokerage(MonthKey Month, decimal Net, int Deals);

/// <summary>
/// Team Home › brokerage against target (REQ-HOME-001). Pure rules over amounts the API reads; money is in rupees,
/// rounded to the paisa.
/// </summary>
public static class BrokerageRules
{
    /// <summary>How many finished months with deals the current run-rate averages (AC-6).</summary>
    public const int RunRateMonths = 3;

    /// <summary>AC-3: Poor below the threshold, Building from it, Target from the target, Excellent from excellent.</summary>
    public static BrokerageZone Zone(decimal net, TargetZones zones) =>
        net >= zones.ExcellentFrom ? BrokerageZone.Excellent
        : net >= zones.TargetFrom ? BrokerageZone.Target
        : net >= zones.BuildingFrom ? BrokerageZone.Building
        : BrokerageZone.Poor;

    /// <summary>
    /// MTD target (pace): the month's target spread evenly over its working days, up to the days done.
    /// Example: ₹2,45,000 at working day 13 of 26 → ₹1,22,500.
    /// </summary>
    public static decimal PaceTarget(decimal monthTarget, int workingDaysDone, int workingDaysInMonth) =>
        workingDaysInMonth <= 0 ? monthTarget : ToPaisa(monthTarget * workingDaysDone / workingDaysInMonth);

    /// <summary>A part as a whole-number percentage of the whole; null when the whole is ₹0 or less.</summary>
    public static int? Percent(decimal part, decimal whole) =>
        whole <= 0m ? null : (int)decimal.Round(part * 100m / whole, 0, MidpointRounding.AwayFromZero);

    /// <summary>Still needed this month: what's left of the target, never below ₹0.</summary>
    public static decimal StillNeeded(decimal monthTarget, decimal done) => Math.Max(0m, monthTarget - done);

    /// <summary>AC-5: "≈ N deals" = still needed ÷ planning net per deal, rounded up. Example: ₹1,13,000 at ₹20,000 → 6.</summary>
    public static int DealsNeeded(decimal stillNeeded, decimal planningNetPerDeal) =>
        stillNeeded <= 0m || planningNetPerDeal <= 0m ? 0 : (int)decimal.Ceiling(stillNeeded / planningNetPerDeal);

    /// <summary>
    /// AC-6: the current run-rate is the average net brokerage of the last 3 finished months that have deals; null
    /// when no finished month has any.
    /// </summary>
    public static decimal? CurrentRunRate(IEnumerable<MonthBrokerage> finishedMonths)
    {
        ArgumentNullException.ThrowIfNull(finishedMonths);
        var recent = finishedMonths.Where(month => month.Deals > 0).OrderByDescending(month => month.Month).Take(RunRateMonths).ToList();
        return recent.Count == 0 ? null : ToPaisa(recent.Average(month => month.Net));
    }

    /// <summary>
    /// Required run-rate: what each month left (this month included) must bring in to reach the financial-year
    /// target, given the finished months. ₹0 once the target is reached.
    /// </summary>
    public static decimal RequiredRunRate(decimal yearTarget, decimal finishedMonthsNet, int monthsLeft) =>
        monthsLeft <= 0 ? 0m : ToPaisa(Math.Max(0m, yearTarget - finishedMonthsNet) / monthsLeft);

    /// <summary>FY landing at the current run-rate: the finished months plus the current rate for each month left.</summary>
    public static decimal? Landing(decimal finishedMonthsNet, decimal? currentRunRate, int monthsLeft) =>
        currentRunRate is { } rate ? ToPaisa(finishedMonthsNet + (rate * monthsLeft)) : null;

    private static decimal ToPaisa(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}