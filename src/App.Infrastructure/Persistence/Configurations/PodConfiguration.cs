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

        // Lets a roster line prove its pod belongs to its team.
        builder.HasAlternateKey(pod => new { pod.TenantId, pod.TeamId, pod.Id });

        // REQ-SETUP-002 AC-2: live pod names are unique within a team ignoring capitals; the migration creates
        // ux_pods_tenant_id_team_id_lower_name in SQL, which also serves "list the pods of a team".
    }
}