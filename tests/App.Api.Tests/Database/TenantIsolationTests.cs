using FluentAssertions;

using Npgsql;

namespace App.Api.Tests.Database;

/// <summary>AC-1.1 and AC-1.2: the RLS tenant-isolation policy, tested through the application's own role.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class TenantIsolationTests(DatabaseFixture database)
{
    [Theory, Trait("AC", "AC-1.1")]
    [MemberData(nameof(CompanyOwnedTables.Names), MemberType = typeof(CompanyOwnedTables))]
    public async Task A_company_reads_none_of_another_companys_rows(string table)
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(companyA.TenantId);

        var ownRows = await Sql.CountAsync(connection, $"select count(*) from {table}");
        var otherRows = await Sql.CountAsync(
            connection, $"select count(*) from {table} where tenant_id = @other", ("other", companyB.TenantId));

        ownRows.Should().BeGreaterThan(0);
        otherRows.Should().Be(0);
    }

    [Theory, Trait("AC", "AC-1.1")]
    [MemberData(nameof(CompanyOwnedTables.Names), MemberType = typeof(CompanyOwnedTables))]
    public async Task A_company_cannot_insert_rows_for_another_company(string table)
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(companyA.TenantId);

        var act = () => Sql.ExecuteAsync(connection, CompanyOwnedTables.InsertNewRow[table], companyB.Parameters());

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Theory, Trait("AC", "AC-1.1")]
    [MemberData(nameof(CompanyOwnedTables.Names), MemberType = typeof(CompanyOwnedTables))]
    public async Task A_company_cannot_update_or_delete_another_companys_rows(string table)
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using (var connection = await database.OpenAppConnectionAsync(companyA.TenantId))
        {
            // Either no row matches (RLS hides it) or the action is not granted at all; both leave B untouched.
            await AttemptAsync(connection, $"update {table} set created_at = timestamptz '2000-01-01' where tenant_id = @other", companyB.TenantId);
            await AttemptAsync(connection, $"delete from {table} where tenant_id = @other", companyB.TenantId);
        }

        await using var superuser = await database.OpenSuperuserConnectionAsync();
        var untouched = await Sql.CountAsync(
            superuser,
            $"select count(*) from {table} where tenant_id = @other and created_at > timestamptz '2000-01-01'",
            ("other", companyB.TenantId));
        untouched.Should().BeGreaterThan(0);
    }

    [Theory, Trait("AC", "AC-1.2")]
    [MemberData(nameof(CompanyOwnedTables.Names), MemberType = typeof(CompanyOwnedTables))]
    public async Task With_no_company_set_nothing_is_read_or_written(string table)
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(tenantId: null);

        var rows = await Sql.CountAsync(connection, $"select count(*) from {table}");
        var insert = () => Sql.ExecuteAsync(connection, CompanyOwnedTables.InsertNewRow[table], company.Parameters());

        rows.Should().Be(0);
        await insert.ShouldBeRefusedWithAsync(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact, Trait("AC", "AC-1.4")]
    public async Task A_row_cannot_point_at_another_companys_row()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(companyA.TenantId);

        var act = () => Sql.ExecuteAsync(
            connection,
            "insert into pods (tenant_id, id, team_id, name) values (@tenant, gen_random_uuid(), @other_team, 'Pod X')",
            ("tenant", companyA.TenantId),
            ("other_team", companyB.TeamId));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.ForeignKeyViolation);
    }

    private static async Task AttemptAsync(NpgsqlConnection connection, string sql, Guid otherTenant)
    {
        try
        {
            await Sql.ExecuteAsync(connection, sql, ("other", otherTenant));
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.InsufficientPrivilege)
        {
            // Not granted to the application at all (for example delete on a soft-deleted table).
        }
    }
}