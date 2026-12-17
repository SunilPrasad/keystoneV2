using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Roles;
using App.Api.Features.SignIn;
using App.Api.Tests.Database;
using App.Domain.Security;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-004 Roles and access: Team setup › Roles, used by the Admin.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class RolesTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    private sealed record Setup(TestCompany Company, ApiClient Admin) : IDisposable
    {
        public void Dispose() => Admin.Dispose();
    }

    private async Task<Setup> SetUpAsync()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        var admin = _api.CreateApiClient();
        await admin.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        return new Setup(company, admin);
    }

    private async Task<(ApiClient Client, Guid MemberId)> SignedInAsync(Setup setup, string? role)
    {
        var email = await setup.Company.AddMemberAsync(database, role);
        await using var connection = await database.OpenSuperuserConnectionAsync();
        var memberId = await Sql.ScalarAsync<Guid>(connection, "select id from members where email = @email", ("email", email));
        var client = _api.CreateApiClient();
        await client.SignInOkAsync(email, TestCompany.Password);
        return (client, memberId);
    }

    private static object Role(string name, params (string Code, PermissionScope? Scope)[] accesses) => new
    {
        name,
        accesses = accesses.Select(access => new { code = access.Code, scope = access.Scope }),
    };

    private static async Task<RolesResponse> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<RolesResponse>(ApiClient.Json))!;
    }

    private static async Task<RoleResponse> CreateAsync(ApiClient admin, string name, params (string Code, PermissionScope? Scope)[] accesses)
    {
        var roles = await ReadAsync(await admin.PostAsync("/api/roles", Role(name, accesses)), HttpStatusCode.Created);
        return roles.Roles.Single(row => row.Name == name.Trim());
    }

    private static async Task<IReadOnlyDictionary<string, PermissionScope>> PermissionsAsync(ApiClient client)
    {
        var me = await client.GetAsync("/api/auth/me");
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await me.Content.ReadFromJsonAsync<MeResponse>(ApiClient.Json))!.Permissions;
    }

    private static async Task ShouldBeRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string message)
    {
        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
        (await ApiClient.DetailAsync(response)).Should().Contain(message);
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-1")]
    public async Task Only_an_admin_can_manage_roles()
    {
        using var setup = await SetUpAsync();
        var (manager, _) = await SignedInAsync(setup, TestRoles.SeniorManager);
        using var anonymous = _api.CreateApiClient();

        await ShouldBeRefusedAsync(await manager.GetAsync("/api/roles"), HttpStatusCode.Forbidden, RoleEndpoints.DeniedMessage);
        await ShouldBeRefusedAsync(await manager.PostAsync("/api/roles", Role("Mine")), HttpStatusCode.Forbidden, RoleEndpoints.DeniedMessage);
        (await anonymous.GetAsync("/api/roles")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        manager.Dispose();
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-1"), Trait("AC", "REQ-SETUP-004 AC-2")]
    public async Task A_new_company_has_only_the_admin_role_and_manage_roles_is_never_offered()
    {
        using var setup = await SetUpAsync();

        var screen = await ReadAsync(await setup.Admin.GetAsync("/api/roles"));

        screen.Roles.Should().ContainSingle().Which.Should().Match<RoleResponse>(role =>
            role.IsAdmin && role.Name == "Admin" && role.People.Single().MemberId == setup.Company.AdminMemberId);
        screen.Accesses.Select(access => access.Code).Should().Contain(["home.view", "deals.close", "targets.view"]).And.NotContain("roles.manage");
        screen.Accesses.Single(access => access.Code == "salaries.view").IsSensitive.Should().BeTrue("AC-11: the screen warns when it is given");
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-3")]
    public async Task A_role_is_created_with_its_accesses_and_a_company_wide_access_is_always_company_scope()
    {
        using var setup = await SetUpAsync();

        var role = await CreateAsync(setup.Admin, " Pod Manager ", ("deals.view", PermissionScope.Pod), ("settings.manage", PermissionScope.Own), ("organisation.manage", null));

        role.Name.Should().Be("Pod Manager");
        role.Accesses.Should().BeEquivalentTo(
        [
            new RoleAccessResponse("deals.view", PermissionScope.Pod),
            new RoleAccessResponse("organisation.manage", PermissionScope.Company),
            new RoleAccessResponse("settings.manage", PermissionScope.Company),
        ]);
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-3")]
    public async Task A_role_needs_a_unique_name_and_accesses_from_the_list_with_a_scope()
    {
        using var setup = await SetUpAsync();
        await CreateAsync(setup.Admin, "Pod Manager");

        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("pod manager")), HttpStatusCode.Conflict, "There is already a role called pod manager.");
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("admin")), HttpStatusCode.Conflict, "There is already a role called admin.");
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("  ")), HttpStatusCode.BadRequest, RoleEndpoints.BlankNameMessage);
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("X", ("roles.manage", PermissionScope.Company))), HttpStatusCode.BadRequest, RoleEndpoints.AccessMessage);
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("X", ("nothing.real", PermissionScope.Company))), HttpStatusCode.BadRequest, RoleEndpoints.AccessMessage);
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("X", ("deals.view", PermissionScope.Pod), ("deals.view", PermissionScope.Own))), HttpStatusCode.BadRequest, RoleEndpoints.AccessMessage);
        await ShouldBeRefusedAsync(await setup.Admin.PostAsync("/api/roles", Role("X", ("deals.view", null))), HttpStatusCode.BadRequest, RoleEndpoints.ScopeMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-3")]
    public async Task A_role_is_renamed_and_its_accesses_replaced()
    {
        using var setup = await SetUpAsync();
        var role = await CreateAsync(setup.Admin, "Pod Manager", ("deals.view", PermissionScope.Pod));

        var screen = await ReadAsync(await setup.Admin.PutAsync($"/api/roles/{role.Id}", Role("Team Head", ("deals.view", PermissionScope.Team), ("targets.set", PermissionScope.Team))));

        screen.Roles.Single(row => row.Id == role.Id).Should().BeEquivalentTo(new RoleResponse(
            role.Id,
            "Team Head",
            false,
            [new RoleAccessResponse("deals.view", PermissionScope.Team), new RoleAccessResponse("targets.set", PermissionScope.Team)],
            []));
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-4"), Trait("AC", "REQ-SETUP-004 AC-12")]
    public async Task Someone_with_several_roles_has_all_their_accesses_with_the_wider_scope_at_once()
    {
        using var setup = await SetUpAsync();
        var (person, memberId) = await SignedInAsync(setup, null);
        var pod = await CreateAsync(setup.Admin, "Pod Manager", ("members.view", PermissionScope.Pod), ("deals.view", PermissionScope.Pod));
        var team = await CreateAsync(setup.Admin, "Team Viewer", ("members.view", PermissionScope.Team));

        var before = await PermissionsAsync(person);
        await ReadAsync(await setup.Admin.PutAsync($"/api/roles/{pod.Id}/people/{memberId}", new { }));
        var screen = await ReadAsync(await setup.Admin.PutAsync($"/api/roles/{team.Id}/people/{memberId}", new { }));
        var after = await PermissionsAsync(person);

        before.Should().BeEmpty();
        after.Should().BeEquivalentTo(new Dictionary<string, PermissionScope>
        {
            ["members.view"] = PermissionScope.Team,
            ["deals.view"] = PermissionScope.Pod,
        });
        screen.Roles.Where(role => role.People.Any(row => row.MemberId == memberId)).Select(role => role.Name).Should().BeEquivalentTo("Pod Manager", "Team Viewer");
        person.Dispose();
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-5")]
    public async Task The_admin_role_cannot_be_changed_or_deleted()
    {
        using var setup = await SetUpAsync();
        var admin = (await ReadAsync(await setup.Admin.GetAsync("/api/roles"))).Roles.Single(role => role.IsAdmin);

        await ShouldBeRefusedAsync(await setup.Admin.PutAsync($"/api/roles/{admin.Id}", Role("Owner")), HttpStatusCode.Conflict, RoleEndpoints.AdminLockedMessage);
        await ShouldBeRefusedAsync(await setup.Admin.DeleteAsync($"/api/roles/{admin.Id}"), HttpStatusCode.Conflict, RoleEndpoints.AdminLockedMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-5"), Trait("AC", "REQ-SETUP-004 AC-6")]
    public async Task Nobody_changes_their_own_roles_so_the_last_admin_stays()
    {
        using var setup = await SetUpAsync();
        var (other, otherId) = await SignedInAsync(setup, null);
        var admin = (await ReadAsync(await setup.Admin.GetAsync("/api/roles"))).Roles.Single(role => role.IsAdmin);
        var me = setup.Company.AdminMemberId;

        await ShouldBeRefusedAsync(await setup.Admin.DeleteAsync($"/api/roles/{admin.Id}/people/{me}"), HttpStatusCode.Conflict, RoleEndpoints.OwnRolesMessage);
        await ReadAsync(await setup.Admin.PutAsync($"/api/roles/{admin.Id}/people/{otherId}", new { }));
        await ShouldBeRefusedAsync(await other.DeleteAsync($"/api/roles/{admin.Id}/people/{otherId}"), HttpStatusCode.Conflict, RoleEndpoints.OwnRolesMessage);
        var screen = await ReadAsync(await other.DeleteAsync($"/api/roles/{admin.Id}/people/{me}"));

        screen.Roles.Single(role => role.IsAdmin).People.Select(person => person.MemberId).Should().Equal(otherId);
        other.Dispose();
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-7")]
    public async Task Deleting_a_role_takes_its_access_from_its_people_at_once()
    {
        using var setup = await SetUpAsync();
        var (person, memberId) = await SignedInAsync(setup, null);
        var role = await CreateAsync(setup.Admin, "Viewer", ("members.view", PermissionScope.Company));
        await ReadAsync(await setup.Admin.PutAsync($"/api/roles/{role.Id}/people/{memberId}", new { }));
        (await person.GetAsync("/api/members")).StatusCode.Should().Be(HttpStatusCode.OK);

        var screen = await ReadAsync(await setup.Admin.DeleteAsync($"/api/roles/{role.Id}"));

        screen.Roles.Should().NotContain(row => row.Id == role.Id);
        (await person.GetAsync("/api/members")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await PermissionsAsync(person)).Should().BeEmpty("AC-8: the app then shows \"You don't have any access yet\"");
        await CreateAsync(setup.Admin, "Viewer");
        person.Dispose();
    }

    [Fact, Trait("AC", "REQ-SETUP-004 AC-14")]
    public async Task Every_change_to_a_role_or_its_people_is_audited()
    {
        using var setup = await SetUpAsync();
        var (person, memberId) = await SignedInAsync(setup, null);
        var role = await CreateAsync(setup.Admin, "Viewer");
        await setup.Admin.PutAsync($"/api/roles/{role.Id}", Role("Viewers", ("members.view", PermissionScope.Pod)));
        await setup.Admin.PutAsync($"/api/roles/{role.Id}/people/{memberId}", new { });
        await setup.Admin.DeleteAsync($"/api/roles/{role.Id}/people/{memberId}");
        await setup.Admin.DeleteAsync($"/api/roles/{role.Id}");
        await using var connection = await database.OpenSuperuserConnectionAsync();

        var actions = await Sql.ScalarAsync<string>(
            connection,
            "select string_agg(action, ',' order by created_at, action) from audit_log where tenant_id = @tenant and entity_type = 'role'",
            ("tenant", setup.Company.TenantId));

        actions!.Split(',').Should().BeEquivalentTo("role.created", "role.changed", "role.person_added", "role.person_removed", "role.deleted");
        person.Dispose();
    }

    [Fact]
    public async Task Another_companys_role_or_person_is_not_found()
    {
        using var setup = await SetUpAsync();
        using var other = await SetUpAsync();
        var theirRole = await CreateAsync(other.Admin, "Theirs");
        var mine = await CreateAsync(setup.Admin, "Mine");

        (await setup.Admin.PutAsync($"/api/roles/{theirRole.Id}", Role("Taken"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await setup.Admin.DeleteAsync($"/api/roles/{theirRole.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await setup.Admin.PutAsync($"/api/roles/{mine.Id}/people/{other.Company.AdminMemberId}", new { })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReadAsync(await other.Admin.GetAsync("/api/roles"))).Roles.Single(role => role.Id == theirRole.Id).Name.Should().Be("Theirs");
    }
}