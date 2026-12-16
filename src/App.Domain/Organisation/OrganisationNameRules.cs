namespace App.Domain.Organisation;

/// <summary>The team and pod name rule (REQ-SETUP-002 AC-2).</summary>
public static class OrganisationNameRules
{
    public const int MaxLength = 100;

    /// <summary>The trimmed name, or null when it is blank or too long.</summary>
    public static string? Normalise(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength ? null : trimmed;
    }

    /// <summary>Names are unique ignoring capitals: "Rentals" and "rentals" are the same name.</summary>
    public static bool SameName(string first, string second) =>
        string.Equals(first, second, StringComparison.OrdinalIgnoreCase);

    /// <summary>"1 person", "3 people" (AC-6 messages).</summary>
    public static string People(int count) => count == 1 ? "1 person" : $"{count} people";
}