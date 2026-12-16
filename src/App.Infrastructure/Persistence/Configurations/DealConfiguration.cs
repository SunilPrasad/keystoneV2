using App.Domain.Deals;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class DealConfiguration : IEntityTypeConfiguration<Deal>
{
    public void Configure(EntityTypeBuilder<Deal> builder)
    {
        builder.ToTable("deals", table =>
        {
            table.HasCheckConstraint("ck_deals_type", SqlChecks.EnumValues<DealType>("type"));
            table.HasCheckConstraint("ck_deals_gross", "gross >= 0");
            table.HasCheckConstraint("ck_deals_share", "share_percent between 0 and 100");
            table.HasCheckConstraint("ck_deals_net", "net >= 0");
            table.HasCheckConstraint("ck_deals_service", $"type <> '{nameof(DealType.Service)}' or gross = 0");
        });

        builder.HasKey(deal => new { deal.TenantId, deal.Id });
        builder.Property(deal => deal.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(deal => deal.Property).HasMaxLength(DealRules.MaxTextLength);
        builder.Property(deal => deal.Renter).HasMaxLength(DealRules.MaxTextLength);
        builder.Property(deal => deal.Gross).HasPrecision(14, 2);
        builder.Property(deal => deal.SharePercent).HasPrecision(5, 2);
        builder.Property(deal => deal.Net).HasPrecision(14, 2);

        // The pod must belong to the deal's team.
        builder.HasOne<Pod>()
            .WithMany()
            .HasForeignKey(deal => new { deal.TenantId, deal.TeamId, deal.PodId })
            .HasPrincipalKey(pod => new { pod.TenantId, pod.TeamId, pod.Id })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(deal => new { deal.TenantId, deal.ClosedByMemberId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(deal => new { deal.TenantId, deal.CoordinatorMemberId })
            .OnDelete(DeleteBehavior.Restrict);

        // A team's deals for a month (the Deals page, Home and the pod totals).
        builder.HasIndex(deal => new { deal.TenantId, deal.TeamId, deal.DealDate });
    }
}