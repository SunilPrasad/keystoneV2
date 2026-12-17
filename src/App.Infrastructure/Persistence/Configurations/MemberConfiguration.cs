using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("members", table =>
        {
            table.HasCheckConstraint(
                "ck_members_left_date",
                "left_date is null or left_date >= joined_date");

            // REQ-SETUP-003 AC-3 and AC-5: people join on the 1st and leave on the last day of a month.
            table.HasCheckConstraint("ck_members_joined_date_first_of_month", SqlChecks.FirstOfMonth("joined_date"));
            table.HasCheckConstraint(
                "ck_members_left_date_last_of_month",
                "left_date is null or extract(day from left_date + 1) = 1");
        });
        builder.Property(member => member.Name).HasMaxLength(200);
        builder.Property(member => member.Email).HasMaxLength(320);
        builder.Property(member => member.IsActive).HasDefaultValue(true);

        // REQ-SETUP-008: the foreign key includes tenant_id, so it can only be a designation of the same company.
        builder.HasOne<Designation>()
            .WithMany()
            .HasForeignKey(member => new { member.TenantId, member.DesignationId })
            .OnDelete(DeleteBehavior.Restrict);

        // The unique email index ignores capitals, so it is created in SQL in the migration:
        // ux_members_tenant_id_lower_email on (tenant_id, lower(email)).
    }
}