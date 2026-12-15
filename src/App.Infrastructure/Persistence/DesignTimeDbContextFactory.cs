using App.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace App.Infrastructure.Persistence;

/// <summary>Used only by the dotnet-ef tool to create and apply migrations.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<KeystoneDbContext>
{
    // Migrations run as the table owner, never as app_user. Set KEYSTONE_MIGRATIONS_DB to apply them;
    // creating a migration does not connect, so the local default is enough there.
    private const string ConnectionStringVariable = "KEYSTONE_MIGRATIONS_DB";
    private const string LocalDefault = "Host=localhost;Database=keystone;Username=keystone_owner";

    public KeystoneDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable) ?? LocalDefault;
        var options = new DbContextOptionsBuilder<KeystoneDbContext>();
        DatabaseRegistration.Configure(options, connectionString);
        return new KeystoneDbContext(options.Options, FixedTenantContext.None, TimeProvider.System);
    }
}