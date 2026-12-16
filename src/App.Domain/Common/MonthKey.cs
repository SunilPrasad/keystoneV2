using System.Globalization;

namespace App.Domain.Common;

/// <summary>A calendar month, for example 2026-12. Stored in the database as its first day.</summary>
public readonly record struct MonthKey : IComparable<MonthKey>
{
    private const int FirstMonth = 1;
    private const int LastMonth = 12;

    public MonthKey(int year, int month)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(month, FirstMonth);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(month, LastMonth);
        ArgumentOutOfRangeException.ThrowIfLessThan(year, DateOnly.MinValue.Year);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, DateOnly.MaxValue.Year);
        Year = year;
        Month = month;
    }

    public int Year { get; }

    public int Month { get; }

    public DateOnly FirstDay => new(Year, Month, 1);

    public DateOnly LastDay => FirstDay.AddMonths(1).AddDays(-1);

    public static MonthKey From(DateOnly date) => new(date.Year, date.Month);

    /// <summary>Reads a first-of-month date, as stored in the database. Any other day is refused.</summary>
    public static MonthKey FromFirstDay(DateOnly firstDay)
    {
        if (firstDay.Day != 1)
        {
            throw new ArgumentException("A month is stored as the 1st of the month.", nameof(firstDay));
        }

        return From(firstDay);
    }

    public static MonthKey Parse(string text) =>
        From(DateOnly.ParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture));

    /// <summary>Reads "yyyy-MM"; false for anything else, including blank.</summary>
    public static bool TryParse(string? text, out MonthKey month)
    {
        month = default;
        if (!DateOnly.TryParseExact(text, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return false;
        }

        month = From(day);
        return true;
    }

    /// <summary>"Nov-2026", as messages show months.</summary>
    public string Label => FirstDay.ToString("MMM-yyyy", CultureInfo.InvariantCulture);

    public MonthKey AddMonths(int months) => From(FirstDay.AddMonths(months));

    public int CompareTo(MonthKey other) => FirstDay.CompareTo(other.FirstDay);

    public static bool operator <(MonthKey left, MonthKey right) => left.CompareTo(right) < 0;

    public static bool operator >(MonthKey left, MonthKey right) => left.CompareTo(right) > 0;

    public static bool operator <=(MonthKey left, MonthKey right) => left.CompareTo(right) <= 0;

    public static bool operator >=(MonthKey left, MonthKey right) => left.CompareTo(right) >= 0;

    public override string ToString() => FirstDay.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}