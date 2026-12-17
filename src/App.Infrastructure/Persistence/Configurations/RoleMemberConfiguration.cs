using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class RoleMemberConfiguration : IEntityTypeConfiguration<RoleMember>
{
    public void Configure(EntityTypeBuilder<RoleMember> builder)
    {
        builder.ToTable("role_members");

        // Each member once per role.
        builder.HasKey(link => new { link.TenantId, link.RoleId, link.MemberId });

        builder.HasOne<Role>()
            .WithMany()
            .HasForeignKey(link => new { link.TenantId, link.RoleId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(link => new { link.TenantId, link.MemberId })
            .OnDelete(DeleteBehavior.Restrict);

        // "What may this member do": loaded on every request.
        builder.HasIndex(link => new { link.TenantId, link.MemberId });
    }
}