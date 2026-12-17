namespace App.Infrastructure.Persistence.Entities;

/// <summary>A company's own named set of permissions (REQ-SETUP-004); members are given one or more roles.</summary>
public sealed class Role : TenantBusinessRecord
{
    public required string Name { get; set; }

    /// <summary>True only for the built-in Admin role, which has every permission and can't be changed or deleted.</summary>
    public bool IsAdmin { get; set; }
}