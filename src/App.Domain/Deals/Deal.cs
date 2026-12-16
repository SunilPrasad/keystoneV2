using App.Domain.Common;

namespace App.Domain.Deals;

/// <summary>The kind of deal (REQ-DEAL-001). The type sets the default LHS share.</summary>
public enum DealType
{
    /// <summary>A deal on a property the company manages. 100% share.</summary>
    DirectPortfolio,

    /// <summary>A deal on an open-market property. 100% share.</summary>
    DirectOpenMarket,

    /// <summary>Another broker brought the renter. 50% share.</summary>
    Intake,

    /// <summary>An outside agent rented our vacancy. 50% share.</summary>
    Release,

    /// <summary>Done as a service, with no brokerage; still counts as a rented deal.</summary>
    Service,
}

/// <summary>The rules for logging a deal (REQ-DEAL-001). Pure; the API supplies today's date and the month.</summary>
public static class DealRules
{
    public const int MaxTextLength = 200;

    private const decimal MaxAmount = 1_000_000_000_000m;

    /// <summary>The label shown for a type, for example "Direct-Open Market".</summary>
    public static string Label(DealType type) => type switch
    {
        DealType.DirectPortfolio => "Direct-Portfolio",
        DealType.DirectOpenMarket => "Direct-Open Market",
        DealType.Intake => "Intake",
        DealType.Release => "Release",
        DealType.Service => "Service",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>The share filled in for a type: Direct 100%, Intake and Release 50%, Service 0%.</summary>
    public static decimal DefaultSharePercent(DealType type) => type switch
    {
        DealType.DirectPortfolio or DealType.DirectOpenMarket => 100m,
        DealType.Intake or DealType.Release => 50m,
        DealType.Service => 0m,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    /// <summary>AC-3: net brokerage = gross × share, to the paisa (half away from zero). Example: 50,000 at 50% → 25,000.</summary>
    public static decimal Net(decimal gross, decimal sharePercent) =>
        decimal.Round(gross * sharePercent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>AC-3: gross is ₹0 or more, to the paisa; a Service deal's gross is always ₹0.</summary>
    public static bool IsValidGross(DealType type, decimal gross) =>
        gross >= 0m && decimal.Round(gross, 2) == gross && gross < MaxAmount && (type != DealType.Service || gross == 0m);

    /// <summary>A share is 0–100%, to two decimals.</summary>
    public static bool IsValidSharePercent(decimal sharePercent) =>
        sharePercent is >= 0m and <= 100m && decimal.Round(sharePercent, 2) == sharePercent;

    /// <summary>AC-4: a deal is logged for this month only, from the 1st up to today.</summary>
    public static bool IsValidDealDate(DateOnly dealDate, DateOnly today) =>
        MonthKey.From(dealDate) == MonthKey.From(today) && dealDate <= today;

    /// <summary>Trims text and returns null when it is blank or too long to store.</summary>
    public static string? NormaliseText(string? text)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxTextLength ? null : trimmed;
    }
}