using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class RosterLineConfiguration : IEntityTypeConfiguration<RosterLine>
{
    public void Configure(EntityTypeBuilder<RosterLine> builder)
    {
        builder.ToTable("roster", table =>
        {
            table.HasCheckConstraint("ck_roster_position", SqlChecks.EnumValues<Position>("position"));

            // AC-2.3: a Senior Manager has no pod; every other position has one.
            table.HasCheckConstraint(
                "ck_roster_pod_by_position",
                $"(position = '{nameof(Position.SeniorManager)}') = (pod_id is null)");

            // AC-2.4: months are stored as their 1st day, and the end is not before the start.
            table.HasCheckConstraint("ck_roster_from_month", SqlChecks.FirstOfMonth("from_month"));
            table.HasCheckConstraint(
                "ck_roster_until_month",
                $"until_month is null or ({SqlChecks.FirstOfMonth("until_month")} and until_month >= from_month)");

            // AC-2.5
            table.HasCheckConstraint("ck_roster_fixed_pay", "fixed_pay >= 0");
        });

        builder.Property(line => line.Position).HasConversion<string>().HasMaxLength(30);
        builder.Property(line => line.FixedPay).HasPrecision(14, 2);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(line => new { line.TenantId, line.MemberId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(line => new { line.TenantId, line.TeamId })
            .OnDelete(DeleteBehavior.Restrict);

        // AC-2.3: the pod must belong to the line's team.
        builder.HasOne<Pod>()
            .WithMany()
            .HasForeignKey(line => new { line.TenantId, line.TeamId, line.PodId })
            .HasPrincipalKey(pod => new { pod.TenantId, pod.TeamId, pod.Id })
            .OnDelete(DeleteBehavior.Restrict);

        // A member's line for a given month.
        builder.HasIndex(line => new { line.TenantId, line.MemberId, line.FromMonth });

        // Pod Pay and target for a month.
        builder.HasIndex(line => new { line.TenantId, line.PodId, line.FromMonth });

        // AC-2.1 and AC-2.2 (no overlapping roster lines, one Manager per pod per month) are exclusion
        // constraints, created in SQL in the migration.
    }
}