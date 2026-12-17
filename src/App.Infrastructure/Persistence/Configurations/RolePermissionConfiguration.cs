using App.Domain.Security;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.ToTable("role_permissions", table =>
            table.HasCheckConstraint("ck_role_permissions_scope", SqlChecks.EnumValues<PermissionScope>("scope")));

        // Each permission once per role.
        builder.HasKey(grant => new { grant.TenantId, grant.RoleId, grant.PermissionCode });
        builder.Property(grant => grant.PermissionCode).HasMaxLength(100);
        builder.Property(grant => grant.Scope).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(grant => new { grant.TenantId, grant.RoleId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Permission>()
            .WithMany()
            .HasForeignKey(grant => grant.PermissionCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}