using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.ToTable("invitations", table =>
            table.HasCheckConstraint("ck_invitations_status", SqlChecks.EnumValues<InvitationStatus>("status")));
        builder.HasKey(invitation => new { invitation.TenantId, invitation.Id });
        builder.Property(invitation => invitation.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(invitation => invitation.Email).HasMaxLength(320);
        builder.Property(invitation => invitation.TokenHash).HasMaxLength(64).IsFixedLength();
        builder.Property(invitation => invitation.Status).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(invitation => new { invitation.TenantId, invitation.MemberId })
            .OnDelete(DeleteBehavior.Restrict);

        // AC-4.1: the link in the email finds its invitation.
        builder.HasIndex(invitation => invitation.TokenHash).IsUnique();
        builder.HasIndex(invitation => new { invitation.TenantId, invitation.MemberId });

        // The one-pending-invitation-per-email rule ignores capitals, so it is created in SQL in the migration.
    }
}