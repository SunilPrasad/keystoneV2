namespace App.Infrastructure.Persistence.Entities;

/// <summary>One action the app checks. Shared table, fixed by the product and written only by migrations.</summary>
public sealed class Permission
{
    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>Shown with a warning when granted, for example viewing salaries.</summary>
    public bool IsSensitive { get; set; }
}