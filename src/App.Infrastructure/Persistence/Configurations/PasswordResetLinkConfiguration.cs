using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class PasswordResetLinkConfiguration : IEntityTypeConfiguration<PasswordResetLink>
{
    public void Configure(EntityTypeBuilder<PasswordResetLink> builder)
    {
        builder.ToTable("password_reset_links");
        builder.HasKey(link => link.TokenHash);
        builder.Property(link => link.TokenHash).HasMaxLength(64).IsFixedLength();
        builder.HasOne<Login>().WithMany().HasForeignKey(link => link.LoginId).OnDelete(DeleteBehavior.Cascade);

        // AC-6: how many links did this login ask for in the last hour?
        builder.HasIndex(link => new { link.LoginId, link.CreatedAt });
    }
}