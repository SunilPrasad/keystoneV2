using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class PermissionConfiguration : IEntityTypeConfiguration<Permission>
{
    public void Configure(EntityTypeBuilder<Permission> builder)
    {
        builder.ToTable("permissions");
        builder.HasKey(permission => permission.Code);
        builder.Property(permission => permission.Code).HasMaxLength(100);
        builder.Property(permission => permission.Name).HasMaxLength(200);
        builder.Property(permission => permission.IsSensitive).HasDefaultValue(false);

        // The foundation actions (REQ-PLAT-001). Feature requirements add their own in later migrations.
        builder.HasData(
            new Permission { Code = "members.view", Name = "View members" },
            new Permission { Code = "members.manage", Name = "Add, edit and remove members" },
            new Permission { Code = "organisation.manage", Name = "Manage teams and pods" },
            new Permission { Code = "salaries.view", Name = "View fixed pay", IsSensitive = true },
            new Permission
            {
                Code = "security_groups.manage",
                Name = "Manage security groups and who is in them",
                IsSensitive = true,
            },
            new Permission { Code = "invitations.manage", Name = "Send and cancel invitations" },
            new Permission { Code = "audit_log.view", Name = "View the audit log" },
            new Permission { Code = "settings.manage", Name = "Change company settings" });
    }
}