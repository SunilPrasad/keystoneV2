using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace App.Infrastructure.Persistence.Configurations;

internal sealed class LoginSessionConfiguration : IEntityTypeConfiguration<LoginSession>
{
    public void Configure(EntityTypeBuilder<LoginSession> builder)
    {
        builder.ToTable("login_sessions");
        builder.HasKey(session => session.Id);
        builder.Property(session => session.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.HasOne<Login>()
            .WithMany()
            .HasForeignKey(session => session.LoginId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}