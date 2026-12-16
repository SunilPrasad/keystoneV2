using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TeamWeeklyOffConfiguration : IEntityTypeConfiguration<TeamWeeklyOff>
{
    public void Configure(EntityTypeBuilder<TeamWeeklyOff> builder)
    {
        builder.ToTable("team_weekly_off", table =>
        {
            table.HasCheckConstraint("ck_team_weekly_off_from_month", SqlChecks.FirstOfMonth("from_month"));
            table.HasCheckConstraint("ck_team_weekly_off_choice", SqlChecks.EnumValues<TeamWeeklyOffChoice>("choice"));
            table.HasCheckConstraint("ck_team_weekly_off_day_of_week", "day_of_week between 0 and 6");

            // A day only with the "Day" choice, and always with it.
            table.HasCheckConstraint(
                "ck_team_weekly_off_day_by_choice",
                $"(choice = '{nameof(TeamWeeklyOffChoice.Day)}') = (day_of_week is not null)");
        });

        // One change per team per month; a later save for the same month replaces it.
        builder.HasKey(change => new { change.TenantId, change.TeamId, change.FromMonth });
        builder.Property(change => change.Choice).HasConversion<string>().HasMaxLength(20);
        builder.Property(change => change.DayOfWeek).HasConversion<short?>();

        builder.HasOne<Team>()
            .WithMany()
            .HasForeignKey(change => new { change.TenantId, change.TeamId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}