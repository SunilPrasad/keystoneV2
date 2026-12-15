using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class SecurityGroupMemberConfiguration : IEntityTypeConfiguration<SecurityGroupMember>
{
    public void Configure(EntityTypeBuilder<SecurityGroupMember> builder)
    {
        builder.ToTable("security_group_members");

        // AC-3.4: each member once per group.
        builder.HasKey(link => new { link.TenantId, link.SecurityGroupId, link.MemberId });

        builder.HasOne<SecurityGroup>()
            .WithMany()
            .HasForeignKey(link => new { link.TenantId, link.SecurityGroupId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(link => new { link.TenantId, link.MemberId })
            .OnDelete(DeleteBehavior.Restrict);

        // "What may this member do": loaded on every request.
        builder.HasIndex(link => new { link.TenantId, link.MemberId });
    }
}