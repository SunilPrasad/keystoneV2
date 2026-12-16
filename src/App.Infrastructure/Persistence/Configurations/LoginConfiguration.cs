using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class LoginConfiguration : IEntityTypeConfiguration<Login>
{
    public void Configure(EntityTypeBuilder<Login> builder)
    {
        builder.ToTable("logins");
        builder.HasKey(login => login.Id);
        builder.Property(login => login.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(login => login.Email).HasMaxLength(320);
        builder.Property(login => login.NormalizedEmail).HasMaxLength(320);
        builder.Property(login => login.PasswordHash).HasMaxLength(500);
        builder.Property(login => login.CreatedAt).HasDefaultValueSql("now()");

        // One email is one login, across all companies (decision on #8).
        builder.HasIndex(login => login.NormalizedEmail).IsUnique();

        // One login per member; the foreign key includes tenant_id so it points at that company's member.
        builder.HasIndex(login => new { login.TenantId, login.MemberId }).IsUnique();
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(login => new { login.TenantId, login.MemberId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Tenant>().WithMany().HasForeignKey(login => login.TenantId).OnDelete(DeleteBehavior.Restrict);
    }
}