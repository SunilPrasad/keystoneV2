using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Teams;
using App.Api.Tests.Database;
using App.Domain.Deals;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>
/// A company with team "Rentals", shared by the Deals and Home tests: Pod A with Rahul (ASM 45,000), Priya (SE
/// 25,000) and Sana (SC 18,000, not in Pod Pay), so Pod A's target is 7 × 70,000 = 4,90,000; Pod B with Vikram (SE
/// 30,000), target 2,10,000; Meera, Senior Manager. Rahul, Priya and Vikram have the "Closer" role, so they close
/// deals; Sana and Meera don't. Everyone starts in this month. The Admin is signed in.
/// </summary>
internal sealed record RentalsTeam(
    TestCompany Company, ApiClient Admin, Guid TeamId, Guid PodA, Guid PodB, Dictionary<string, Guid> People) : IDisposable
{
    public static async Task<RentalsTeam> SetUpAsync(DatabaseFixture database, ApiFactory api)
    {
        var company = await TestCompany.CreateAsync(database, api.Clock.Now);
        var admin = api.CreateApiClient();
        await admin.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var created = await admin.PostAsync("/api/teams", new { name = "Rentals" });
        var team = (await created.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        var withPodB = await admin.PostAsync($"/api/teams/{team.Id}/pods", new { name = "Pod B" });
        team = (await withPodB.Content.ReadFromJsonAsync<TeamsResponse>(ApiClient.Json))!.Teams.Single();
        var podA = team.Pods.Single(pod => pod.Name == "Pod A").Id;
        var podB = team.Pods.Single(pod => pod.Name == "Pod B").Id;

        var people = new Dictionary<string, Guid>
        {
            ["Rahul"] = await AddAsync(admin, "Rahul", Line(team.Id, podA, Position.Manager, 45_000m)),
            ["Priya"] = await AddAsync(admin, "Priya", Line(team.Id, podA, Position.SalesExecutive, 25_000m)),
            ["Sana"] = await AddAsync(admin, "Sana", Line(team.Id, podA, Position.SalesCoordinator, 18_000m)),
            ["Vikram"] = await AddAsync(admin, "Vikram", Line(team.Id, podB, Position.SalesExecutive, 30_000m)),
            ["Meera"] = await AddAsync(admin, "Meera", Line(team.Id, null, Position.SeniorManager, 90_000m)),
        };
        foreach (var closer in new[] { "Rahul", "Priya", "Vikram" })
        {
            await company.GiveRoleAsync(database, people[closer], TestRoles.Closer);
        }

        return new RentalsTeam(company, admin, team.Id, podA, podB, people);
    }

    public void Dispose() => Admin.Dispose();

    /// <summary>A roster line, with Pod Pay ticked as the position's default.</summary>
    public static object Line(Guid teamId, Guid? podId, Position position, decimal pay) => new
    {
        teamId,
        podId,
        position,
        fixedPay = pay,
        inPodPay = PositionRules.InPodPayByDefault(position),
    };

    public static async Task<Guid> AddAsync(ApiClient admin, string name, object line)
    {
        var response = await admin.PostAsync(
            "/api/members", new { name, email = $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", firstLine = line });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<IdOnly>(ApiClient.Json))!.Id;
    }

    /// <summary>A deal from a past month, which the API won't log, written straight to the database for Pod A.</summary>
    public async Task<Guid> InsertPastDealAsync(DatabaseFixture database, string dealDate, DealType type, decimal gross, decimal net)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        return await Sql.ScalarAsync<Guid>(
            connection,
            """
            insert into deals (tenant_id, id, team_id, pod_id, closed_by_member_id, deal_date, property, type, gross, share_percent, net)
              values (@tenant, gen_random_uuid(), @team, @pod, @member, @date::date, 'Flat 9', @type, @gross, 50, @net)
            returning id
            """,
            ("tenant", Company.TenantId),
            ("team", TeamId),
            ("pod", PodA),
            ("member", People["Rahul"]),
            ("date", dealDate),
            ("type", type.ToString()),
            ("gross", gross),
            ("net", net));
    }

    /// <summary>A member who can sign in, with a role from <see cref="TestRoles"/>, placed on the roster from this month by the Admin.</summary>
    public async Task<ApiClient> SignedInMemberAsync(DatabaseFixture database, ApiFactory api, string role, object line)
    {
        var email = await Company.AddMemberAsync(database, role);
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var memberId = await Sql.ScalarAsync<Guid>(connection, "select id from members where email = @email", ("email", email));
        var placed = await Admin.PostAsync($"/api/members/{memberId}/roster", new { fromMonth = "2026-12", line });
        placed.StatusCode.Should().Be(HttpStatusCode.OK, await placed.Content.ReadAsStringAsync());
        var client = api.CreateApiClient();
        await client.SignInOkAsync(email, TestCompany.Password);
        return client;
    }

    private sealed record IdOnly(Guid Id);
}