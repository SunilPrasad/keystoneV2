using App.Infrastructure.Persistence;
using App.Infrastructure.Tenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Testcontainers.PostgreSql;

namespace App.Api.Tests.Database;

/// <summary>
/// A fresh database with every migration applied. Uses the PostgreSQL server in KEYSTONE_TEST_DB (a superuser
/// connection string to a disposable server) when set, otherwise starts one in Docker.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private const string ExternalServerVariable = "KEYSTONE_TEST_DB";
    private const string AppRolePassword = "app_user_test_only";

    private PostgreSqlContainer? _container;
    private string _serverConnectionString = string.Empty;
    private string _databaseName = string.Empty;

    /// <summary>Superuser connection: bypasses RLS, used only to arrange data and inspect results.</summary>
    public string SuperuserConnectionString { get; private set; } = string.Empty;

    /// <summary>The application's connection: app_user, so RLS applies exactly as in production.</summary>
    public string AppConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        _serverConnectionString = Environment.GetEnvironmentVariable(ExternalServerVariable) ?? await StartContainerAsync();
        _databaseName = $"keystone_test_{Guid.NewGuid():N}"[..30];

        await using (var server = new NpgsqlConnection(_serverConnectionString))
        {
            await server.OpenAsync();

            // Separate commands: CREATE DATABASE cannot run in a batch with other statements.
            string[] setup =
            [
                """
                do $$ begin
                  if not exists (select from pg_roles where rolname = 'app_user') then
                    create role app_user login nobypassrls;
                  end if;
                end $$;
                """,
                $"alter role app_user password '{AppRolePassword}'",
                $"create database {_databaseName}",
            ];
            foreach (var statement in setup)
            {
                await using var command = server.CreateCommand();
                command.CommandText = statement;
                await command.ExecuteNonQueryAsync();
            }
        }

        SuperuserConnectionString = new NpgsqlConnectionStringBuilder(_serverConnectionString)
        {
            Database = _databaseName,
        }.ConnectionString;
        AppConnectionString = new NpgsqlConnectionStringBuilder(SuperuserConnectionString)
        {
            Username = "app_user",
            Password = AppRolePassword,
        }.ConnectionString;

        await using var migrator = CreateDbContext(SuperuserConnectionString, FixedTenantContext.None);
        await migrator.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        if (_container is not null)
        {
            await _container.DisposeAsync();
            return;
        }

        await using var server = new NpgsqlConnection(_serverConnectionString);
        await server.OpenAsync();
        await using var command = server.CreateCommand();
        command.CommandText = $"drop database if exists {_databaseName} with (force)";
        await command.ExecuteNonQueryAsync();
    }

    public KeystoneDbContext CreateAppDbContext(ITenantContext tenantContext) =>
        CreateDbContext(AppConnectionString, tenantContext);

    /// <summary>Opens an application connection working for one company (null = no company set).</summary>
    public async Task<NpgsqlConnection> OpenAppConnectionAsync(Guid? tenantId)
    {
        var connection = new NpgsqlConnection(AppConnectionString);
        await connection.OpenAsync();
        await Sql.ExecuteAsync(
            connection,
            "select set_config('app.tenant_id', @tenant, false)",
            ("tenant", tenantId?.ToString() ?? string.Empty));
        return connection;
    }

    public async Task<NpgsqlConnection> OpenSuperuserConnectionAsync()
    {
        var connection = new NpgsqlConnection(SuperuserConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    private static KeystoneDbContext CreateDbContext(string connectionString, ITenantContext tenantContext)
    {
        var options = new DbContextOptionsBuilder<KeystoneDbContext>();
        DatabaseRegistration.Configure(options, connectionString);
        return new KeystoneDbContext(options.Options, tenantContext, TimeProvider.System);
    }

    private async Task<string> StartContainerAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await _container.StartAsync();
        return _container.GetConnectionString();
    }
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}