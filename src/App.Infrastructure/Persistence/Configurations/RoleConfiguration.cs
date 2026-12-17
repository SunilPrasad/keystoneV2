using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("roles");
        builder.Property(role => role.Name).HasMaxLength(100);
        builder.Property(role => role.IsAdmin).HasDefaultValue(false);

        // REQ-SETUP-004 AC-3: names are unique in the company, ignoring capitals.
        builder.HasIndex(role => new { role.TenantId, role.Name })
            .IsUnique()
            .HasFilter("deleted_at is null")
            .HasDatabaseName("ux_roles_tenant_id_name");

        // At most one Admin role per company.
        builder.HasIndex(role => role.TenantId)
            .IsUnique()
            .HasFilter("is_admin")
            .HasDatabaseName("ux_roles_one_admin_role");
    }
}