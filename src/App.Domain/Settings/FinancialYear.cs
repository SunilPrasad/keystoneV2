using System.Globalization;

using App.Domain.Common;

namespace App.Domain.Settings;

/// <summary>
/// A company's financial year (REQ-SETUP-001 AC-3). It starts in the company's chosen month; no year is built in.
/// A year that starts in January is labelled with its calendar year ("FY 2026"); any other with both years
/// ("FY 2026-27").
/// </summary>
public readonly record struct FinancialYear
{
    private FinancialYear(MonthKey firstMonth) => FirstMonth = firstMonth;

    public MonthKey FirstMonth { get; }

    public MonthKey LastMonth => FirstMonth.AddMonths(11);

    public string Label => FirstMonth.Month == 1
        ? string.Create(CultureInfo.InvariantCulture, $"FY {FirstMonth.Year}")
        : string.Create(CultureInfo.InvariantCulture, $"FY {FirstMonth.Year}-{(FirstMonth.Year + 1) % 100:00}");

    /// <summary>The financial year that contains <paramref name="date"/>, for a year starting in <paramref name="startMonth"/>.</summary>
    public static FinancialYear For(DateOnly date, int startMonth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(startMonth, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(startMonth, 12);

        var startYear = date.Month >= startMonth ? date.Year : date.Year - 1;
        return new FinancialYear(new MonthKey(startYear, startMonth));
    }

    public bool Contains(MonthKey month) => month >= FirstMonth && month <= LastMonth;

    public override string ToString() => Label;
}