namespace App.Infrastructure.Persistence.Entities;

/// <summary>A row that belongs to one company. TenantId and CreatedAt are set by the DbContext, never by callers.</summary>
public abstract class TenantOwnedEntity
{
    public Guid TenantId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The member who created the row; null means the system.</summary>
    public Guid? CreatedBy { get; set; }
}