namespace App.Infrastructure.Persistence.Entities;

/// <summary>One important change. Append-only: the application can add entries but never change them.</summary>
public sealed class AuditEntry : TenantOwnedEntity
{
    public Guid Id { get; set; }

    /// <summary>What happened, for example "security_group_member.added".</summary>
    public required string Action { get; set; }

    /// <summary>The kind of record changed, for example "member".</summary>
    public required string EntityType { get; set; }

    public Guid? EntityId { get; set; }

    /// <summary>JSON of the values before the change.</summary>
    public string? Before { get; set; }

    /// <summary>JSON of the values after the change.</summary>
    public string? After { get; set; }
}