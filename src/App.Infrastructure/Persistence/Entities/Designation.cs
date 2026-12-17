namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A job title from the company's own list (REQ-SETUP-008), such as "Sales Executive". A label only: no access, pay,
/// target or check depends on it.
/// </summary>
public sealed class Designation : TenantBusinessRecord
{
    public required string Name { get; set; }
}