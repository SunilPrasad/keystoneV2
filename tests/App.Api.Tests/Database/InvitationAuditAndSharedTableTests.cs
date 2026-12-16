using FluentAssertions;

using Npgsql;

namespace App.Api.Tests.Database;

/// <summary>AC-4.1 to AC-4.3: invitations, the append-only audit log and the shared tables.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class InvitationAuditAndSharedTableTests(DatabaseFixture database)
{
    private const string InsertInvitation = """
        insert into invitations (tenant_id, id, member_id, email, token_hash, status, expires_at)
          values (@tenant, gen_random_uuid(), @member, @email, @token_hash, 'Pending', now() + interval '7 days')
        """;

    [Fact, Trait("AC", "AC-4.1")]
    public async Task Only_one_pending_invitation_per_email_ignoring_capitals()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);
        await Invite(connection, company, "Priya@Example.com");

        var act = () => Invite(connection, company, "priya@example.com");

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.UniqueViolation);
    }

    [Fact, Trait("AC", "AC-4.1")]
    public async Task A_cancelled_invitation_does_not_block_a_new_one()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);
        await Invite(connection, company, "priya@example.com");
        await Sql.ExecuteAsync(
            connection,
            "update invitations set status = 'Cancelled' where lower(email) = 'priya@example.com'");

        var act = () => Invite(connection, company, "priya@example.com");

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "AC-4.1")]
    public async Task The_invitation_keeps_a_64_character_hash_not_the_link()
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();

        var length = await Sql.ScalarAsync<int>(
            connection,
            """
            select character_maximum_length from information_schema.columns
            where table_name = 'invitations' and column_name = 'token_hash'
            """);
        var otherTokenColumns = await Sql.CountAsync(
            connection,
            """
            select count(*) from information_schema.columns
            where table_name = 'invitations' and column_name like '%token%' and column_name <> 'token_hash'
            """);

        length.Should().Be(64);
        otherTokenColumns.Should().Be(0);
    }

    [Fact, Trait("AC", "AC-4.2")]
    public async Task The_application_adds_audit_entries_but_cannot_change_or_delete_them()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var add = () => Sql.ExecuteAsync(
            connection,
            "insert into audit_log (tenant_id, id, action, entity_type) values (@tenant, gen_random_uuid(), 'test', 'test')",
            ("tenant", company.TenantId));
        var change = () => Sql.ExecuteAsync(connection, "update audit_log set action = 'changed'");
        var delete = () => Sql.ExecuteAsync(connection, "delete from audit_log");

        await add.Should().NotThrowAsync();
        await change.ShouldBeRefusedWithAsync(PostgresErrorCodes.InsufficientPrivilege);
        await delete.ShouldBeRefusedWithAsync(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact, Trait("AC", "AC-4.3")]
    public async Task The_application_sees_only_its_own_company_row()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(companyA.TenantId);

        var visible = await Sql.ScalarAsync<Guid>(connection, "select id from tenants");
        var count = await Sql.CountAsync(connection, "select count(*) from tenants");

        visible.Should().Be(companyA.TenantId);
        count.Should().Be(1);
    }

    [Theory, Trait("AC", "AC-4.3")]
    [InlineData("update tenants set name = 'Renamed'")]
    [InlineData("insert into tenants (name, status) values ('X', 'Active')")]
    [InlineData("delete from logins")]
    [InlineData("delete from login_sessions")]
    [InlineData("update permissions set name = 'Renamed'")]
    [InlineData("insert into permissions (code, name, is_sensitive) values ('x.y', 'X', false)")]
    public async Task The_application_cannot_change_companies_or_permissions_or_delete_logins(string sql)
    {
        var company = await CompanySeed.CreateAsync(database);
        await using var connection = await database.OpenAppConnectionAsync(company.TenantId);

        var act = () => Sql.ExecuteAsync(connection, sql);

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.InsufficientPrivilege);
    }

    private static Task<int> Invite(NpgsqlConnection connection, CompanySeed company, string email) =>
        Sql.ExecuteAsync(
            connection,
            InsertInvitation,
            ("tenant", company.TenantId),
            ("member", company.MemberId),
            ("email", email),
            ("token_hash", CompanySeed.RandomTokenHash()));
}