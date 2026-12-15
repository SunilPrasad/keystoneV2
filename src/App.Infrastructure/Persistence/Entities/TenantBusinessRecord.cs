namespace App.Infrastructure.Persistence.Entities;

/// <summary>A company-owned business record with its own id, deleted softly so it can be restored.</summary>
public abstract class TenantBusinessRecord : TenantOwnedEntity
{
    public Guid Id { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public Guid? DeletedBy { get; set; }
}