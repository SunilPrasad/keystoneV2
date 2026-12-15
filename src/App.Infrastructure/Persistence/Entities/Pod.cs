namespace App.Infrastructure.Persistence.Entities;

public sealed class Pod : TenantBusinessRecord
{
    public Guid TeamId { get; set; }

    public required string Name { get; set; }
}