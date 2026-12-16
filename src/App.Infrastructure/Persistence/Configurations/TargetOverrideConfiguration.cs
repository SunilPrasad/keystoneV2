using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TargetOverrideConfiguration : IEntityTypeConfiguration<TargetOverride>
{
    public void Configure(EntityTypeBuilder<TargetOverride> builder)
    {
        builder.ToTable("target_overrides", table =>
        {
            table.HasCheckConstraint("ck_target_overrides_month", SqlChecks.FirstOfMonth("month"));
            table.HasCheckConstraint("ck_target_overrides_amount", "amount >= 0");
        });

        builder.HasKey(row => new { row.TenantId, row.Id });
        builder.Property(row => row.Amount).HasPrecision(14, 2);

        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(row => new { row.TenantId, row.TeamId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Pod>()
            .WithMany()
            .HasForeignKey(row => new { row.TenantId, row.PodId })
            .OnDelete(DeleteBehavior.Restrict);

        // One override per pod per month, and one per team per month (the team's own, with no pod).
        builder.HasIndex(row => new { row.TenantId, row.PodId, row.Month })
            .IsUnique()
            .HasFilter("pod_id is not null")
            .HasDatabaseName("ux_target_overrides_pod_month");
        builder.HasIndex(row => new { row.TenantId, row.TeamId, row.Month })
            .IsUnique()
            .HasFilter("pod_id is null")
            .HasDatabaseName("ux_target_overrides_team_month");
    }
}