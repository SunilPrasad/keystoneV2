namespace App.Infrastructure.Persistence.Entities;

public sealed class SecurityGroup : TenantBusinessRecord
{
    public required string Name { get; set; }

    /// <summary>True only for the built-in Admin group, which cannot be edited or deleted.</summary>
    public bool IsSystem { get; set; }
}