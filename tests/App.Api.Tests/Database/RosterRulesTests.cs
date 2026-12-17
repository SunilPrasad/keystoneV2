using FluentAssertions;

using Npgsql;

namespace App.Api.Tests.Database;

/// <summary>AC-2.1, AC-2.3 to AC-2.5 and REQ-SETUP-008 AC-6: rules the database guarantees for roster lines.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class RosterRulesTests(DatabaseFixture database)
{
    private const string InsertLine = """
        insert into roster (tenant_id, id, member_id, team_id, pod_id, fixed_pay, in_pod_pay, from_month, until_month)
          values (@tenant, gen_random_uuid(), @member, @team, @pod, @pay, @inPodPay, @from, @until)
        """;

    [Fact, Trait("AC", "AC-2.1")]
    public async Task A_pay_change_from_november_follows_a_line_ending_in_october()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        await AddLineAsync(connection, company, member, 40000m, "2026-04-01", "2026-10-01");
        await AddLineAsync(connection, company, member, 45000m, "2026-11-01", until: null);

        var lines = await Sql.CountAsync(
            connection, "select count(*) from roster where member_id = @member", ("member", member));
        lines.Should().Be(2);
    }

    [Fact, Trait("AC", "AC-2.1")]
    public async Task A_second_line_in_force_in_the_same_month_is_refused()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;
        await AddLineAsync(connection, company, member, 40000m, "2026-04-01", "2026-10-01");
        await AddLineAsync(connection, company, member, 45000m, "2026-11-01", until: null);

        var act = () => AddLineAsync(connection, company, member, 42000m, "2026-10-01", until: null);

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.ExclusionViolation);
    }

    [Fact, Trait("AC", "AC-2.1")]
    public async Task A_deleted_line_does_not_block_a_replacement()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;
        await AddLineAsync(connection, company, member, 40000m, "2026-04-01", until: null);
        await Sql.ExecuteAsync(
            connection, "update roster set deleted_at = now() where member_id = @member", ("member", member));

        var act = () => AddLineAsync(connection, company, member, 41000m, "2026-04-01", until: null);

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-6")]
    public async Task A_pod_can_have_any_mix_of_people()
    {
        // The seeded company already has someone in Pod A from Apr-2026 onwards.
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        var act = () => AddLineAsync(connection, company, member, 30000m, "2026-04-01", until: null);

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-6")]
    public async Task Anyone_can_have_a_line_without_a_pod()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        var act = () => Sql.ExecuteAsync(
            connection, InsertLine, LineParameters(company, member, 50000m, "2026-04-01", until: null, pod: null));

        await act.Should().NotThrowAsync();
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-6")]
    public async Task Only_someone_in_a_pod_counts_toward_pod_pay()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        var act = () => Sql.ExecuteAsync(
            connection, InsertLine, LineParameters(company, member, 50000m, "2026-04-01", until: null, pod: null, inPodPay: true));

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.CheckViolation);
    }

    [Fact, Trait("AC", "AC-2.3")]
    public async Task The_pod_must_belong_to_the_lines_team()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;
        var otherTeam = Guid.NewGuid();
        await Sql.ExecuteAsync(
            connection,
            "insert into teams (tenant_id, id, name) values (@tenant, @team, 'ISD')",
            ("tenant", company.TenantId),
            ("team", otherTeam));

        // Rentals' Pod A under the ISD team.
        var parameters = LineParameters(company, member, 25000m, "2026-04-01", until: null, company.PodId);
        parameters[2] = ("team", otherTeam);
        var act = () => Sql.ExecuteAsync(connection, InsertLine, parameters);

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.ForeignKeyViolation);
    }

    [Theory, Trait("AC", "AC-2.4")]
    [InlineData("2026-04-15", null)]
    [InlineData("2026-04-01", "2026-05-15")]
    [InlineData("2026-06-01", "2026-05-01")]
    public async Task Months_start_on_the_first_and_do_not_end_before_they_start(string from, string? until)
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        var act = () => AddLineAsync(connection, company, member, 25000m, from, until);

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.CheckViolation);
    }

    [Fact, Trait("AC", "AC-2.5")]
    public async Task Fixed_pay_is_kept_to_the_paisa()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;
        await AddLineAsync(connection, company, member, 25000.50m, "2026-04-01", until: null);

        var pay = await Sql.ScalarAsync<decimal>(
            connection, "select fixed_pay from roster where member_id = @member", ("member", member));

        pay.Should().Be(25000.50m);
    }

    [Fact, Trait("AC", "AC-2.5")]
    public async Task Negative_fixed_pay_is_refused()
    {
        var (company, connection, member) = await ArrangeAsync();
        await using var _ = connection;

        var act = () => AddLineAsync(connection, company, member, -1m, "2026-04-01", until: null);

        await act.ShouldBeRefusedWithAsync(PostgresErrorCodes.CheckViolation);
    }

    private async Task<(CompanySeed Company, NpgsqlConnection Connection, Guid Member)> ArrangeAsync()
    {
        var company = await CompanySeed.CreateAsync(database);
        var connection = await database.OpenAppConnectionAsync(company.TenantId);
        var member = Guid.NewGuid();
        await Sql.ExecuteAsync(
            connection,
            "insert into members (tenant_id, id, name, email, joined_date) values (@tenant, @member, 'Priya', @member || '@example.com', date '2026-04-01')",
            ("tenant", company.TenantId),
            ("member", member));
        return (company, connection, member);
    }

    private static Task<int> AddLineAsync(
        NpgsqlConnection connection,
        CompanySeed company,
        Guid member,
        decimal pay,
        string from,
        string? until) =>
        Sql.ExecuteAsync(connection, InsertLine, LineParameters(company, member, pay, from, until, company.PodId));

    private static (string Name, object Value)[] LineParameters(
        CompanySeed company,
        Guid member,
        decimal pay,
        string from,
        string? until,
        Guid? pod,
        bool inPodPay = false) =>
    [
        ("tenant", company.TenantId),
        ("member", member),
        ("team", company.TeamId),
        ("pod", pod is null ? DBNull.Value : pod.Value),
        ("pay", pay),
        ("inPodPay", inPodPay),
        ("from", DateOnly.Parse(from, System.Globalization.CultureInfo.InvariantCulture)),
        ("until", until is null ? DBNull.Value : DateOnly.Parse(until, System.Globalization.CultureInfo.InvariantCulture)),
    ];
}