using System.Reflection;

using App.Infrastructure.Persistence.Entities;
using App.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

namespace App.Infrastructure.Persistence;

/// <summary>
/// The application's database session. Company isolation is applied here (global query filter, stamped tenant id)
/// and again by PostgreSQL row level security, through <see cref="TenantConnectionInterceptor"/>.
/// </summary>
public sealed class KeystoneDbContext(
    DbContextOptions<KeystoneDbContext> options,
    ITenantContext tenantContext,
    TimeProvider timeProvider) : DbContext(options)
{
    /// <summary>Name of the query filter that hides other companies' rows. Never ignore it.</summary>
    public const string TenantFilter = "Tenant";

    /// <summary>Name of the query filter that hides soft-deleted rows. Ignore it only to list or restore deleted rows.</summary>
    public const string SoftDeleteFilter = "SoftDelete";

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<Permission> Permissions => Set<Permission>();

    public DbSet<Team> Teams => Set<Team>();

    public DbSet<Pod> Pods => Set<Pod>();

    public DbSet<TeamWeeklyOff> TeamWeeklyOff => Set<TeamWeeklyOff>();

    public DbSet<TeamTargetSettings> TeamTargetSettings => Set<TeamTargetSettings>();

    public DbSet<TargetOverride> TargetOverrides => Set<TargetOverride>();

    public DbSet<Deal> Deals => Set<Deal>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Designation> Designations => Set<Designation>();

    public DbSet<RosterLine> Roster => Set<RosterLine>();

    public DbSet<MemberWeeklyOff> MemberWeeklyOff => Set<MemberWeeklyOff>();

    public DbSet<Role> Roles => Set<Role>();

    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();

    public DbSet<RoleMember> RoleMembers => Set<RoleMember>();

    public DbSet<Invitation> Invitations => Set<Invitation>();

    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();

    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();

    public DbSet<CompanyWeeklyOff> CompanyWeeklyOff => Set<CompanyWeeklyOff>();

    /// <summary>Platform table (the sign-in directory): not filtered by company. Use only through the sign-in service.</summary>
    public DbSet<Login> Logins => Set<Login>();

    /// <summary>Platform table: not filtered by company. Use only through the sign-in service.</summary>
    public DbSet<LoginSession> LoginSessions => Set<LoginSession>();

    /// <summary>Platform table (REQ-SETUP-005): not filtered by company. Use only through the sign-in service.</summary>
    public DbSet<InvitationLink> InvitationLinks => Set<InvitationLink>();

    /// <summary>Platform table (REQ-SETUP-006): not filtered by company. Use only through the sign-in service.</summary>
    public DbSet<PasswordResetLink> PasswordResetLinks => Set<PasswordResetLink>();

    // Read by the query filters on every query, so the current company is a parameter, not a constant.
    private Guid? CurrentTenantId => tenantContext.TenantId;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        StampChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        StampChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        optionsBuilder.AddInterceptors(new TenantConnectionInterceptor(tenantContext));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        // Needed by the exclusion constraints on roster (uuid equality inside a GiST index).
        modelBuilder.HasPostgresExtension("btree_gist");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(KeystoneDbContext).Assembly);

        foreach (var clrType in modelBuilder.Model.GetEntityTypes().Select(entityType => entityType.ClrType).ToList())
        {
            if (typeof(TenantOwnedEntity).IsAssignableFrom(clrType))
            {
                InvokeGeneric(nameof(ConfigureTenantOwned), clrType, modelBuilder);
            }

            if (typeof(TenantBusinessRecord).IsAssignableFrom(clrType))
            {
                InvokeGeneric(nameof(ConfigureBusinessRecord), clrType, modelBuilder);
            }
        }
    }

    private void InvokeGeneric(string methodName, Type entityType, ModelBuilder modelBuilder) =>
        typeof(KeystoneDbContext)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)!
            .MakeGenericMethod(entityType)
            .Invoke(this, [modelBuilder]);

    private void ConfigureTenantOwned<TEntity>(ModelBuilder modelBuilder)
        where TEntity : TenantOwnedEntity
    {
        var entity = modelBuilder.Entity<TEntity>();

        entity.HasOne<Tenant>().WithMany().HasForeignKey(row => row.TenantId).OnDelete(DeleteBehavior.Restrict);
        entity.Property(row => row.CreatedAt).HasDefaultValueSql("now()");

        // Who created the row; the foreign key includes tenant_id so it can only be a member of the same company.
        entity.HasOne<Member>()
            .WithMany()
            .HasForeignKey(row => new { row.TenantId, row.CreatedBy })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasQueryFilter(TenantFilter, row => row.TenantId == CurrentTenantId);
    }

    private static void ConfigureBusinessRecord<TEntity>(ModelBuilder modelBuilder)
        where TEntity : TenantBusinessRecord
    {
        var entity = modelBuilder.Entity<TEntity>();

        entity.HasKey(row => new { row.TenantId, row.Id });
        entity.Property(row => row.Id).HasDefaultValueSql("gen_random_uuid()");

        entity.HasOne<Member>()
            .WithMany()
            .HasForeignKey(row => new { row.TenantId, row.DeletedBy })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasQueryFilter(SoftDeleteFilter, row => row.DeletedAt == null);
    }

    private void StampChanges()
    {
        var now = timeProvider.GetUtcNow();

        foreach (var entry in ChangeTracker.Entries<TenantOwnedEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    // The company always comes from the tenant context, whatever the caller put in the entity.
                    entry.Entity.TenantId = tenantContext.TenantId
                        ?? throw new InvalidOperationException("No company is set for this unit of work.");
                    entry.Entity.CreatedAt = now;
                    entry.Entity.CreatedBy = tenantContext.ActingMemberId;
                    break;

                case EntityState.Modified when entry.Property(row => row.TenantId).IsModified:
                    throw new InvalidOperationException("A row cannot be moved to another company.");

                case EntityState.Deleted when entry.Entity is TenantBusinessRecord record:
                    // Business records are deleted softly so they can be restored.
                    entry.State = EntityState.Modified;
                    record.DeletedAt = now;
                    record.DeletedBy = tenantContext.ActingMemberId;
                    break;
            }
        }
    }
}