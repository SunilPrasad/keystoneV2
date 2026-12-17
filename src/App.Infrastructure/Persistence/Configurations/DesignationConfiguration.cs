using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class DesignationConfiguration : IEntityTypeConfiguration<Designation>
{
    public void Configure(EntityTypeBuilder<Designation> builder)
    {
        builder.ToTable("designations");
        builder.Property(designation => designation.Name).HasMaxLength(100);

        // REQ-SETUP-008 AC-2: names are unique in the company ignoring capitals, so the unique index is created in
        // SQL in the migration: ux_designations_tenant_id_lower_name on (tenant_id, lower(name)).
    }
}