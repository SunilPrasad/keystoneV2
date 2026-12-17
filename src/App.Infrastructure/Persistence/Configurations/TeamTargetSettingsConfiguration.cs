using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TeamTargetSettingsConfiguration : IEntityTypeConfiguration<TeamTargetSettings>
{
    public void Configure(EntityTypeBuilder<TeamTargetSettings> builder)
    {
        builder.ToTable("team_target_settings", table =>
        {
            table.HasCheckConstraint("ck_team_target_settings_from_month", SqlChecks.FirstOfMonth("from_month"));

            // REQ-PLAN-001 AC-6: limits rise, building < target < excellent, all above 0.
            table.HasCheckConstraint(
                "ck_team_target_settings_rising",
                "building_from > 0 and building_from < target_multiple and target_multiple < excellent_from");
            table.HasCheckConstraint("ck_team_target_settings_planning_net", "planning_net_per_deal > 0");
        });

        // One change per team per month; a later save for the same month replaces it.
        builder.HasKey(change => new { change.TenantId, change.TeamId, change.FromMonth });
        builder.Property(change => change.TargetMultiple).HasPrecision(7, 2);
        builder.Property(change => change.BuildingFrom).HasPrecision(7, 2);
        builder.Property(change => change.ExcellentFrom).HasPrecision(7, 2);

        // Rows saved before REQ-HOME-001 take the default.
        builder.Property(change => change.PlanningNetPerDeal).HasPrecision(14, 2).HasDefaultValue(20_000m);

        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(change => new { change.TenantId, change.TeamId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}