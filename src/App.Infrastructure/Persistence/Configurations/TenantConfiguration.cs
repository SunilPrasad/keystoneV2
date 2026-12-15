using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("tenants", table =>
        {
            table.HasCheckConstraint("ck_tenants_status", SqlChecks.EnumValues<TenantStatus>("status"));
            table.HasCheckConstraint(
                "ck_tenants_financial_year_start_month",
                "financial_year_start_month between 1 and 12");
        });
        builder.HasKey(tenant => tenant.Id);
        builder.Property(tenant => tenant.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(tenant => tenant.Name).HasMaxLength(200);
        builder.Property(tenant => tenant.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(tenant => tenant.TimeZone).HasMaxLength(64);
        builder.Property(tenant => tenant.CreatedAt).HasDefaultValueSql("now()");
    }
}