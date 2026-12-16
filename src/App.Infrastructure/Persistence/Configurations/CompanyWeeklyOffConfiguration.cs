using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class CompanyWeeklyOffConfiguration : IEntityTypeConfiguration<CompanyWeeklyOff>
{
    public void Configure(EntityTypeBuilder<CompanyWeeklyOff> builder)
    {
        builder.ToTable("company_weekly_off", table =>
        {
            table.HasCheckConstraint("ck_company_weekly_off_from_month", "extract(day from from_month) = 1");
            table.HasCheckConstraint("ck_company_weekly_off_day_of_week", "day_of_week between 0 and 6");
        });

        // One change per month; a later save for the same month replaces it.
        builder.HasKey(change => new { change.TenantId, change.FromMonth });
        builder.Property(change => change.DayOfWeek).HasConversion<short?>();
    }
}