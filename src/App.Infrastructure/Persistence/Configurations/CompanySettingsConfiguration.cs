using App.Domain.Organisation;
using App.Domain.Settings;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class CompanySettingsConfiguration : IEntityTypeConfiguration<CompanySettings>
{
    public void Configure(EntityTypeBuilder<CompanySettings> builder)
    {
        builder.ToTable("company_settings", table =>
        {
            table.HasCheckConstraint(
                "ck_company_settings_financial_year_start_month",
                "financial_year_start_month between 1 and 12");

            // REQ-SETUP-005 AC-2.
            table.HasCheckConstraint(
                "ck_company_settings_invitation_expiry_days",
                $"invitation_expiry_days between {InvitationRules.MinimumExpiryDays} and {InvitationRules.MaximumExpiryDays}");
        });
        builder.Property(settings => settings.InvitationExpiryDays).HasDefaultValue(7);
        builder.HasKey(settings => settings.TenantId);
        builder.Property(settings => settings.Name).HasMaxLength(CompanyNameRules.MaxLength);
        builder.Property(settings => settings.TimeZone).HasMaxLength(64);
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(settings => new { settings.TenantId, settings.UpdatedBy })
            .OnDelete(DeleteBehavior.Restrict);
    }
}