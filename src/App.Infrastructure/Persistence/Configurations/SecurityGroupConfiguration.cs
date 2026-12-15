using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class SecurityGroupConfiguration : IEntityTypeConfiguration<SecurityGroup>
{
    public void Configure(EntityTypeBuilder<SecurityGroup> builder)
    {
        builder.ToTable("security_groups");
        builder.Property(group => group.Name).HasMaxLength(100);

        // A group is an ordinary group unless the platform creates it as the Admin group.
        builder.Property(group => group.IsSystem).HasDefaultValue(false);

        // AC-3.1
        builder.HasIndex(group => new { group.TenantId, group.Name })
            .IsUnique()
            .HasFilter("deleted_at is null");

        // AC-3.3: at most one Admin group per company.
        builder.HasIndex(group => group.TenantId)
            .IsUnique()
            .HasFilter("is_system")
            .HasDatabaseName("ux_security_groups_one_admin_group");
    }
}