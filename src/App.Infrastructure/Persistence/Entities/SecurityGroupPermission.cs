using App.Domain.Security;

namespace App.Infrastructure.Persistence.Entities;

public sealed class SecurityGroupPermission : TenantOwnedEntity
{
    public Guid SecurityGroupId { get; set; }

    public required string PermissionCode { get; set; }

    public PermissionScope Scope { get; set; }
}