using App.Domain.Security;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class SecurityGroupPermissionConfiguration : IEntityTypeConfiguration<SecurityGroupPermission>
{
    public void Configure(EntityTypeBuilder<SecurityGroupPermission> builder)
    {
        builder.ToTable("security_group_permissions", table =>
            table.HasCheckConstraint(
                "ck_security_group_permissions_scope",
                SqlChecks.EnumValues<PermissionScope>("scope")));

        // AC-3.4: each permission once per group.
        builder.HasKey(grant => new { grant.TenantId, grant.SecurityGroupId, grant.PermissionCode });
        builder.Property(grant => grant.PermissionCode).HasMaxLength(100);
        builder.Property(grant => grant.Scope).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<SecurityGroup>()
            .WithMany()
            .HasForeignKey(grant => new { grant.TenantId, grant.SecurityGroupId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Permission>()
            .WithMany()
            .HasForeignKey(grant => grant.PermissionCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}