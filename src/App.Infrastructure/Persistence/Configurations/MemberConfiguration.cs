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

        // The unique email index ignores capitals, so it is created in SQL in the migration:
        // ux_members_tenant_id_lower_email on (tenant_id, lower(email)).
    }
}