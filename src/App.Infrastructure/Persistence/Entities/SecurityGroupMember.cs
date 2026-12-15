namespace App.Infrastructure.Persistence.Entities;

public sealed class SecurityGroupMember : TenantOwnedEntity
{
    public Guid SecurityGroupId { get; set; }

    public Guid MemberId { get; set; }
}