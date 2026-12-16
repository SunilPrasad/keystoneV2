namespace App.Domain.Organisation;

/// <summary>One roster line as Pod Pay sees it for a month.</summary>
public readonly record struct PodPayLine(Position Position, decimal FixedPay, bool InPodPay);

/// <summary>
/// Pod Pay (glossary, REQ-SETUP-003 AC-7): the total fixed pay of a pod's lines with "In Pod Pay" ticked, for one
/// month. Always calculated, never stored. Example: ASM 45,000 + SE 25,000 = 70,000; an SC isn't included.
/// </summary>
public static class PodPay
{
    public static decimal For(IEnumerable<PodPayLine> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        return lines.Where(line => line.InPodPay).Sum(line => line.FixedPay);
    }

    /// <summary>AC-8: someone counted in Pod Pay with no fixed pay adds nothing to the pod's target.</summary>
    public static bool AddsNothing(PodPayLine line) => line.InPodPay && line.FixedPay == 0m;

    /// <summary>Fixed pay is in rupees to the paisa: 0 or more, at most two decimals.</summary>
    public static bool IsValidFixedPay(decimal amount) => amount >= 0m && decimal.Round(amount, 2) == amount && amount < 1_000_000_000_000m;
}