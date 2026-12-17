using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class InvitationLinkConfiguration : IEntityTypeConfiguration<InvitationLink>
{
    public void Configure(EntityTypeBuilder<InvitationLink> builder)
    {
        builder.ToTable("invitation_links");
        builder.HasKey(link => link.TokenHash);
        builder.Property(link => link.TokenHash).HasMaxLength(64).IsFixedLength();
        builder.Property(link => link.NormalizedEmail).HasMaxLength(320);

        // The foreign key includes tenant_id, so a link can only point at an invitation of its own company.
        builder.HasOne<Invitation>()
            .WithMany()
            .HasForeignKey(link => new { link.TenantId, link.InvitationId })
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(link => link.TenantId).OnDelete(DeleteBehavior.Restrict);

        // AC-8: is this email already invited by another company?
        builder.HasIndex(link => link.NormalizedEmail);
    }
}