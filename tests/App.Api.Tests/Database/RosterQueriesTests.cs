using App.Api.Platform.Roster;
using App.Domain.Common;
using App.Infrastructure.Tenancy;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Tests.Database;

/// <summary>REQ-SETUP-003: the database's "lines active in a month" gives the same answer as the domain rule.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class RosterQueriesTests(DatabaseFixture database)
{
    [Fact, Trait("AC", "REQ-SETUP-003")]
    public async Task Active_in_a_month_matches_the_domain_rule_at_every_edge()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using (var connection = await database.OpenSuperuserConnectionAsync())
        {
            // The seed's line runs from Apr 2026 onwards. Add people whose lines end, start later, or both.
            await Sql.ExecuteAsync(
                connection,
                """
                insert into members (tenant_id, id, name, email, joined_date) values
                  (@tenant, @ended, 'Ended', 'ended.' || @tenant::text || '@example.com', date '2026-04-01'),
                  (@tenant, @later, 'Later', 'later.' || @tenant::text || '@example.com', date '2026-04-01'),
                  (@tenant, @window, 'Window', 'window.' || @tenant::text || '@example.com', date '2026-04-01');
                insert into roster (tenant_id, id, member_id, team_id, fixed_pay, in_pod_pay, from_month, until_month) values
                  (@tenant, gen_random_uuid(), @ended, @team, 30000, false, date '2026-04-01', date '2026-09-01'),
                  (@tenant, gen_random_uuid(), @later, @team, 30000, false, date '2026-11-01', null),
                  (@tenant, gen_random_uuid(), @window, @team, 30000, false, date '2026-06-01', date '2026-06-01');
                """,
                ("tenant", company.TenantId),
                ("team", company.TeamId),
                ("ended", Guid.NewGuid()),
                ("later", Guid.NewGuid()),
                ("window", Guid.NewGuid()));
        }

        await using var db = database.CreateAppDbContext(new FixedTenantContext(company.TenantId));
        var all = await db.Roster.AsNoTracking().Select(line => new { line.Id, line.FromMonth, line.UntilMonth }).ToListAsync();

        foreach (var text in new[] { "2026-03", "2026-04", "2026-05", "2026-06", "2026-07", "2026-09", "2026-10", "2026-11", "2027-01" })
        {
            var month = MonthKey.Parse(text);
            var fromDatabase = await db.Roster.AsNoTracking().ActiveIn(month).Select(line => line.Id).ToListAsync();
            var fromDomain = all.Where(line => RosterQueries.Period(line.Id, line.FromMonth, line.UntilMonth).Covers(month)).Select(line => line.Id);

            fromDatabase.Should().BeEquivalentTo(fromDomain, because: $"both answer for {text}");
        }
    }
}