using App.Domain.Common;

namespace App.Domain.Plan;

/// <summary>
/// A team's target settings (REQ-PLAN-001 AC-6), as multiples of Pod Pay: the target multiple, where the "building"
/// zone starts and where "excellent" starts. The target zone always starts at the target itself.
/// <see cref="PlanningNetPerDeal"/> (REQ-HOME-001 AC-5) is the net brokerage a deal is planned at, used to say how
/// many deals are still needed.
/// </summary>
public readonly record struct TargetSettings(decimal Multiple, decimal BuildingFrom, decimal ExcellentFrom, decimal PlanningNetPerDeal)
{
    /// <summary>A new team's planning net per deal until someone changes it.</summary>
    public const decimal DefaultPlanningNetPerDeal = 20_000m;

    /// <summary>What a team uses until someone changes it: 7× Pod Pay, building from 5×, excellent from 10×, ₹20,000 a deal.</summary>
    public static TargetSettings Default { get; } = new(7m, 5m, 10m, DefaultPlanningNetPerDeal);
}

/// <summary>One change of a team's target settings, in force from <see cref="FromMonth"/> until the next change.</summary>
public readonly record struct TargetSettingsChange(MonthKey FromMonth, TargetSettings Settings);

/// <summary>Where each zone starts, in rupees: below <see cref="BuildingFrom"/> is "nothing yet".</summary>
public readonly record struct TargetZones(decimal BuildingFrom, decimal TargetFrom, decimal ExcellentFrom);

/// <summary>The monthly pod target (glossary: Pod target, REQ-PLAN-001). Pure rules; the API supplies Pod Pay.</summary>
public static class PodTarget
{
    private const decimal MaxMultiple = 1000m;

    /// <summary>AC-1: the target multiple × Pod Pay, to the paisa. With a whole-number multiple it is exact.</summary>
    public static decimal Computed(decimal podPay, TargetSettings settings) => ToPaisa(settings.Multiple * podPay);

    /// <summary>AC-3: an override replaces the computed target.</summary>
    public static decimal Used(decimal computed, decimal? overrideAmount) => overrideAmount ?? computed;

    /// <summary>AC-4: the team target is the sum of its pods' targets used, unless the team has its own override.</summary>
    public static decimal TeamUsed(IEnumerable<decimal> podTargetsUsed, decimal? teamOverride)
    {
        ArgumentNullException.ThrowIfNull(podTargetsUsed);
        return teamOverride ?? podTargetsUsed.Sum();
    }

    /// <summary>
    /// AC-7: the zones as amounts. They are set as multiples of Pod Pay and move in proportion to the target used,
    /// so the target zone always starts at the target. Example: target used 3,50,000 at 7× → building from
    /// 2,50,000, excellent from 5,00,000.
    /// </summary>
    public static TargetZones Zones(decimal targetUsed, TargetSettings settings) => new(
        ToPaisa(targetUsed * settings.BuildingFrom / settings.Multiple),
        targetUsed,
        ToPaisa(targetUsed * settings.ExcellentFrom / settings.Multiple));

    /// <summary>AC-6: every multiple above 0 and at most two decimals, and the limits rise: building &lt; target &lt; excellent.</summary>
    public static bool IsValid(TargetSettings settings) =>
        IsValidMultiple(settings.BuildingFrom)
        && IsValidMultiple(settings.Multiple)
        && IsValidMultiple(settings.ExcellentFrom)
        && settings.BuildingFrom < settings.Multiple
        && settings.Multiple < settings.ExcellentFrom
        && IsValidPlanningNetPerDeal(settings.PlanningNetPerDeal);

    /// <summary>REQ-HOME-001 AC-5: above ₹0, to the paisa.</summary>
    public static bool IsValidPlanningNetPerDeal(decimal amount) => amount > 0m && IsValidAmount(amount);

    /// <summary>AC-3: an override is ₹0 or more, to the paisa.</summary>
    public static bool IsValidAmount(decimal amount) =>
        amount >= 0m && decimal.Round(amount, 2) == amount && amount < 1_000_000_000_000m;

    /// <summary>The settings in force in a month: the latest change from that month or before, else the defaults.</summary>
    public static TargetSettings SettingsFor(MonthKey month, IEnumerable<TargetSettingsChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return ChangeFor(month, changes)?.Settings ?? TargetSettings.Default;
    }

    /// <summary>The change in force in a month, or null while the team still uses the defaults.</summary>
    public static TargetSettingsChange? ChangeFor(MonthKey month, IEnumerable<TargetSettingsChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return changes.Where(change => change.FromMonth <= month).OrderBy(change => change.FromMonth).Cast<TargetSettingsChange?>().LastOrDefault();
    }

    private static bool IsValidMultiple(decimal value) => value > 0m && value <= MaxMultiple && decimal.Round(value, 2) == value;

    private static decimal ToPaisa(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}