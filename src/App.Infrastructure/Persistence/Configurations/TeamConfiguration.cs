using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("teams", table => table.HasCheckConstraint(
            "ck_teams_target_override",
            "target_override is null or target_override >= 0"));
        builder.Property(team => team.Name).HasMaxLength(100);
        builder.Property(team => team.TargetOverride).HasPrecision(14, 2);

        // REQ-SETUP-002 AC-2: live team names are unique in a company ignoring capitals. EF can't model an index on
        // lower(name), so the migration creates ux_teams_tenant_id_lower_name in SQL.
    }
}