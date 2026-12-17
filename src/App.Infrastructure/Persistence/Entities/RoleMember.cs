namespace App.Infrastructure.Persistence.Entities;

/// <summary>A member given a role.</summary>
public sealed class RoleMember : TenantOwnedEntity
{
    public Guid RoleId { get; set; }

    public Guid MemberId { get; set; }
}