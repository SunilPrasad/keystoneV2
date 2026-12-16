using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class MemberWeeklyOffConfiguration : IEntityTypeConfiguration<MemberWeeklyOff>
{
    public void Configure(EntityTypeBuilder<MemberWeeklyOff> builder)
    {
        builder.ToTable("member_weekly_off", table =>
        {
            table.HasCheckConstraint("ck_member_weekly_off_from_month", SqlChecks.FirstOfMonth("from_month"));
            table.HasCheckConstraint("ck_member_weekly_off_choice", SqlChecks.EnumValues<MemberWeeklyOffChoice>("choice"));
            table.HasCheckConstraint("ck_member_weekly_off_day_of_week", "day_of_week between 0 and 6");
            table.HasCheckConstraint(
                "ck_member_weekly_off_day_by_choice",
                $"(choice = '{nameof(MemberWeeklyOffChoice.Day)}') = (day_of_week is not null)");
        });

        builder.HasKey(change => new { change.TenantId, change.MemberId, change.FromMonth });
        builder.Property(change => change.Choice).HasConversion<string>().HasMaxLength(20);
        builder.Property(change => change.DayOfWeek).HasConversion<short?>();

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(change => new { change.TenantId, change.MemberId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}