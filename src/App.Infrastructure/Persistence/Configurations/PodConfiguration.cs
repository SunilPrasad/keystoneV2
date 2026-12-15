using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class PodConfiguration : IEntityTypeConfiguration<Pod>
{
    public void Configure(EntityTypeBuilder<Pod> builder)
    {
        builder.ToTable("pods");
        builder.Property(pod => pod.Name).HasMaxLength(100);

        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(pod => new { pod.TenantId, pod.TeamId })
            .OnDelete(DeleteBehavior.Restrict);

        // Lets a member history line prove its pod belongs to its team (AC-2.3).
        builder.HasAlternateKey(pod => new { pod.TenantId, pod.TeamId, pod.Id });

        // AC-3.1: pod names are unique within a team; also serves "list the pods of a team".
        builder.HasIndex(pod => new { pod.TenantId, pod.TeamId, pod.Name })
            .IsUnique()
            .HasFilter("deleted_at is null");
    }
}