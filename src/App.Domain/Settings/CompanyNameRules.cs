namespace App.Domain.Settings;

/// <summary>The company name rule (REQ-SETUP-001 AC-2).</summary>
public static class CompanyNameRules
{
    public const int MaxLength = 200;

    /// <summary>The trimmed name, or null when it is blank or too long.</summary>
    public static string? Normalise(string? name)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxLength ? null : trimmed;
    }
}