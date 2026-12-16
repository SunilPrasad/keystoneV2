using App.Domain.Common;

namespace App.Domain.Organisation;

/// <summary>Where a member stands this month (REQ-SETUP-003b AC-2).</summary>
public enum MemberStatus
{
    Working,
    Leaving,
    Left,
}

/// <summary>The member rules of REQ-SETUP-003.</summary>
public static class MemberRules
{
    public const int NameMaxLength = 200;
    public const int EmailMaxLength = 320;

    /// <summary>The trimmed name, or null when it is blank or too long.</summary>
    public static string? NormaliseName(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > NameMaxLength ? null : trimmed;
    }

    /// <summary>The trimmed email, or null when it doesn't look like one (something@something.something).</summary>
    public static string? NormaliseEmail(string? email)
    {
        var trimmed = email?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > EmailMaxLength || trimmed.Contains(' ', StringComparison.Ordinal))
        {
            return null;
        }

        var at = trimmed.IndexOf('@', StringComparison.Ordinal);
        var dot = trimmed.LastIndexOf('.');
        return at > 0 && at == trimmed.LastIndexOf('@') && dot > at + 1 && dot < trimmed.Length - 1 ? trimmed : null;
    }

    /// <summary>AC-3: members join on the 1st of a month.</summary>
    public static bool IsValidJoinDate(DateOnly date) => date.Day == 1;

    /// <summary>AC-5: members leave on the last day of a month, and that month still counts in full.</summary>
    public static bool IsValidLeaveDate(DateOnly date) => date.AddDays(1).Day == 1;

    /// <summary>Working with no leaving date; Leaving when it falls in this month or later; Left when it's earlier.</summary>
    public static MemberStatus StatusFor(DateOnly? leftDate, MonthKey currentMonth) => leftDate switch
    {
        null => MemberStatus.Working,
        { } date when MonthKey.From(date) >= currentMonth => MemberStatus.Leaving,
        _ => MemberStatus.Left,
    };
}