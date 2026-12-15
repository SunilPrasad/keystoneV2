using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.ToTable("teams", table =>
        {
            table.HasCheckConstraint("ck_teams_team_type", SqlChecks.EnumValues<TeamType>("team_type"));
            table.HasCheckConstraint(
                "ck_teams_target_override",
                "target_override is null or target_override >= 0");
        });
        builder.Property(team => team.Name).HasMaxLength(100);
        builder.Property(team => team.TeamType).HasConversion<string>().HasMaxLength(20);
        builder.Property(team => team.TargetOverride).HasPrecision(14, 2);

        // AC-3.1: no two live teams with the same name in a company.
        builder.HasIndex(team => new { team.TenantId, team.Name })
            .IsUnique()
            .HasFilter("deleted_at is null");
    }
}