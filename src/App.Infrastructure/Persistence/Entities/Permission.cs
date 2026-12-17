namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One action the app checks, shown on screens as an "access". Shared table, fixed by the product and written only by
/// migrations.
/// </summary>
public sealed class Permission
{
    public required string Code { get; set; }

    public required string Name { get; set; }

    /// <summary>The part of the app it belongs to, to group the list on the Roles screen.</summary>
    public required string Area { get; set; }

    /// <summary>Order on the Roles screen.</summary>
    public int SortOrder { get; set; }

    /// <summary>Shown with a warning when given, for example viewing salaries.</summary>
    public bool IsSensitive { get; set; }

    /// <summary>A company-wide action, so it is always given at Company scope.</summary>
    public bool IsCompanyOnly { get; set; }

    /// <summary>Held only by the Admin role and never offered for other roles, for example managing roles.</summary>
    public bool IsAdminOnly { get; set; }
}