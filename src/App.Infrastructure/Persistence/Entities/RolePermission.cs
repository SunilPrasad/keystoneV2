using App.Domain.Security;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>A permission a role gives, with whose data it covers.</summary>
public sealed class RolePermission : TenantOwnedEntity
{
    public Guid RoleId { get; set; }

    public required string PermissionCode { get; set; }

    public PermissionScope Scope { get; set; }
}