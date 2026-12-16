using FluentAssertions;

namespace App.Api.Tests.Database;

/// <summary>AC-1.3: every company-owned table has RLS enabled and forced, with exactly one tenant-isolation policy.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class RowLevelSecurityCoverageTests(DatabaseFixture database)
{
    [Fact, Trait("AC", "AC-1.3")]
    public async Task Every_table_with_tenant_id_is_covered_by_the_isolation_tests()
    {
        var tables = await TablesWithTenantIdAsync();

        tables.Should().BeEquivalentTo(CompanyOwnedTables.InsertNewRow.Keys);
    }

    [Fact, Trait("AC", "AC-1.3")]
    public async Task Every_table_with_tenant_id_has_forced_rls_and_only_the_isolation_policy()
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();

        foreach (var table in await TablesWithTenantIdAsync())
        {
            var isForced = await Sql.ScalarAsync<bool>(
                connection,
                "select relrowsecurity and relforcerowsecurity from pg_class where oid = @table::regclass",
                ("table", table));
            var policies = await Sql.ScalarAsync<string>(
                connection,
                "select string_agg(policyname, ',') from pg_policies where schemaname = 'public' and tablename = @table",
                ("table", table));

            isForced.Should().BeTrue($"{table} must have row level security enabled and forced");
            policies.Should().Be("tenant_isolation", $"{table} must have exactly one policy");
        }
    }

    private async Task<List<string>> TablesWithTenantIdAsync()
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            select table_name from information_schema.columns
            where table_schema = 'public' and column_name = 'tenant_id'
            order by table_name
            """;
        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables.Where(table => !CompanyOwnedTables.PlatformTablesWithTenantId.ContainsKey(table)).ToList();
    }
}