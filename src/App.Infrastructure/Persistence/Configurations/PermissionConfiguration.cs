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
        builder.Property(permission => permission.Area).HasMaxLength(50);
        builder.Property(permission => permission.IsSensitive).HasDefaultValue(false);
        builder.Property(permission => permission.IsCompanyOnly).HasDefaultValue(false);
        builder.Property(permission => permission.IsAdminOnly).HasDefaultValue(false);

        // REQ-SETUP-004: the list of accesses a company can give its roles. Later features add their own.
        builder.HasData(
            new Permission { Code = "home.view", Name = "View Home", Area = "Home", SortOrder = 10 },
            new Permission { Code = "deals.view", Name = "View deals", Area = "Deals", SortOrder = 20 },
            new Permission { Code = "deals.close", Name = "Close deals (log a deal)", Area = "Deals", SortOrder = 21 },
            new Permission { Code = "deals.edit", Name = "Edit and delete deals", Area = "Deals", SortOrder = 22 },
            new Permission { Code = "members.view", Name = "View members", Area = "People", SortOrder = 30 },
            new Permission { Code = "members.manage", Name = "Manage members", Area = "People", SortOrder = 31 },
            new Permission { Code = "salaries.view", Name = "View salaries", Area = "People", SortOrder = 32, IsSensitive = true },
            new Permission { Code = "targets.view", Name = "View targets", Area = "Plan", SortOrder = 40 },
            new Permission { Code = "targets.set", Name = "Set targets", Area = "Plan", SortOrder = 41 },
            new Permission { Code = "organisation.manage", Name = "Manage teams and pods", Area = "Company", SortOrder = 50, IsCompanyOnly = true },
            new Permission { Code = "invitations.manage", Name = "Manage logins", Area = "Company", SortOrder = 51, IsCompanyOnly = true },
            new Permission { Code = "settings.manage", Name = "Company settings", Area = "Company", SortOrder = 52, IsCompanyOnly = true },
            new Permission { Code = "audit_log.view", Name = "View change log", Area = "Company", SortOrder = 53, IsCompanyOnly = true },
            new Permission
            {
                Code = "roles.manage",
                Name = "Manage roles",
                Area = "Company",
                SortOrder = 90,
                IsSensitive = true,
                IsCompanyOnly = true,
                IsAdminOnly = true,
            },
            new Permission
            {
                Code = "designations.manage",
                Name = "Manage designations",
                Area = "Company",
                SortOrder = 91,
                IsCompanyOnly = true,
                IsAdminOnly = true,
            });
    }
}