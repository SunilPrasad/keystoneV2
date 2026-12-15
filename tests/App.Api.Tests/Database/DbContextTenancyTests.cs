using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;
using App.Infrastructure.Tenancy;

using FluentAssertions;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Tests.Database;

/// <summary>The EF Core layer of company isolation, and soft delete, through the application's role.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class DbContextTenancyTests(DatabaseFixture database)
{
    [Fact, Trait("AC", "AC-1.1")]
    public async Task Queries_return_only_the_current_companys_rows()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        await CompanySeed.CreateAsync(database);
        await using var db = database.CreateAppDbContext(new FixedTenantContext(companyA.TenantId));

        var teams = await db.Teams.AsNoTracking().Select(team => team.TenantId).Distinct().ToListAsync();

        teams.Should().Equal(companyA.TenantId);
    }

    [Fact, Trait("AC", "AC-1.1")]
    public async Task Rls_still_hides_other_companies_when_the_query_filter_is_bypassed()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var db = database.CreateAppDbContext(new FixedTenantContext(companyA.TenantId));

        var otherTeams = await db.Teams
            .IgnoreQueryFilters()
            .AsNoTracking()
            .CountAsync(team => team.TenantId == companyB.TenantId);

        otherTeams.Should().Be(0);
    }

    [Fact, Trait("AC", "AC-1.1")]
    public async Task A_new_row_takes_the_company_from_the_context_not_from_the_caller()
    {
        var companyA = await CompanySeed.CreateAsync(database);
        var companyB = await CompanySeed.CreateAsync(database);
        await using var db = database.CreateAppDbContext(new FixedTenantContext(companyA.TenantId, companyA.MemberId));
        var team = new Team { TenantId = companyB.TenantId, Name = "Service", TeamType = TeamType.Service };

        db.Teams.Add(team);
        await db.SaveChangesAsync();

        team.TenantId.Should().Be(companyA.TenantId);
        team.CreatedBy.Should().Be(companyA.MemberId);
    }

    [Fact, Trait("AC", "AC-1.2")]
    public async Task Saving_without_a_company_is_refused()
    {
        await using var db = database.CreateAppDbContext(FixedTenantContext.None);
        db.Teams.Add(new Team { Name = "Service", TeamType = TeamType.Service });

        var act = () => db.SaveChangesAsync();

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Removing_a_team_deletes_it_softly()
    {
        var company = await CompanySeed.CreateAsync(database);
        await using (var db = database.CreateAppDbContext(new FixedTenantContext(company.TenantId, company.MemberId)))
        {
            var isd = new Team { Name = "ISD", TeamType = TeamType.Isd };
            db.Teams.Add(isd);
            await db.SaveChangesAsync();
            db.Teams.Remove(isd);
            await db.SaveChangesAsync();
        }

        await using var check = database.CreateAppDbContext(new FixedTenantContext(company.TenantId));
        var visible = await check.Teams.AsNoTracking().CountAsync(team => team.Name == "ISD");
        var deleted = await check.Teams
            .IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter])
            .AsNoTracking()
            .SingleAsync(team => team.Name == "ISD");

        visible.Should().Be(0);
        deleted.DeletedAt.Should().NotBeNull();
        deleted.DeletedBy.Should().Be(company.MemberId);
    }
}