using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("members", table =>
            table.HasCheckConstraint(
                "ck_members_left_date",
                "left_date is null or left_date >= joined_date"));
        builder.Property(member => member.Name).HasMaxLength(200);
        builder.Property(member => member.Email).HasMaxLength(320);
        builder.Property(member => member.Auth0Id).HasColumnName("auth0_id").HasMaxLength(200);

        // AC-3.2: one login is at most one member per company. Finds the member on every request.
        builder.HasIndex(member => new { member.TenantId, member.Auth0Id })
            .IsUnique()
            .HasFilter("auth0_id is not null and deleted_at is null");

        // The unique email index ignores capitals, so it is created in SQL in the migration:
        // ux_members_tenant_id_lower_email on (tenant_id, lower(email)).
    }
}