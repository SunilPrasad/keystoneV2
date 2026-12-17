using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Designations;
using App.Api.Features.Members;
using App.Api.Features.Roles;
using App.Api.Tests.Database;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-008 Designations replace positions: Team setup › Designations and a designation on each person.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class DesignationsTests(DatabaseFixture database) : IDisposable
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

    private static async Task<DesignationsResponse> ReadAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        response.StatusCode.Should().Be(expected, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<DesignationsResponse>(ApiClient.Json))!;
    }

    private static async Task<DesignationResponse> CreateAsync(ApiClient admin, string name) =>
        (await ReadAsync(await admin.PostAsync("/api/designations", new { name }), HttpStatusCode.Created))
            .Designations.Single(designation => designation.Name == name);

    private static async Task<MemberDetail> AddMemberAsync(ApiClient admin, string name, Guid? designationId)
    {
        var response = await admin.PostAsync(
            "/api/members", new { name, email = $"{name.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com", designationId });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json))!;
    }

    private static async Task<MemberDetail> SetDesignationAsync(ApiClient admin, MemberDetail member, Guid? designationId)
    {
        var response = await admin.PutAsync($"/api/members/{member.Id}", new { member.Name, member.Email, designationId });
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json))!;
    }

    private static async Task<MemberDetail> DetailAsync(ApiClient admin, Guid memberId) =>
        (await (await admin.GetAsync($"/api/members/{memberId}")).Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json))!;

    [Fact, Trait("AC", "REQ-SETUP-008 AC-1")]
    public async Task Only_an_admin_can_manage_designations_and_no_other_role_can_be_given_it()
    {
        using var setup = await SetUpAsync();
        var email = await setup.Company.AddMemberAsync(database, TestRoles.SeniorManager);
        using var manager = _api.CreateApiClient();
        await manager.SignInOkAsync(email, TestCompany.Password);
        using var anonymous = _api.CreateApiClient();

        foreach (var response in new[]
        {
            await manager.GetAsync("/api/designations"),
            await manager.PostAsync("/api/designations", new { name = "SE" }),
        })
        {
            response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await ApiClient.DetailAsync(response)).Should().Be("Only an Admin can manage designations.");
        }

        (await anonymous.GetAsync("/api/designations")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var roles = (await (await setup.Admin.GetAsync("/api/roles")).Content.ReadFromJsonAsync<RolesResponse>(ApiClient.Json))!;
        roles.Accesses.Select(access => access.Code).Should().NotContain("designations.manage");
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-2")]
    public async Task A_new_company_has_no_designations_and_each_needs_a_name_unique_ignoring_capitals()
    {
        using var setup = await SetUpAsync();

        var empty = await ReadAsync(await setup.Admin.GetAsync("/api/designations"));
        await CreateAsync(setup.Admin, "SE");
        var clash = await setup.Admin.PostAsync("/api/designations", new { name = " se " });
        var blank = await setup.Admin.PostAsync("/api/designations", new { name = " " });

        empty.Designations.Should().BeEmpty();
        clash.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(clash)).Should().Be("There is already a designation called se.");
        blank.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await blank.Content.ReadAsStringAsync()).Should().Contain(DesignationEndpoints.BlankNameMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-3"), Trait("AC", "REQ-SETUP-008 AC-5")]
    public async Task A_person_has_one_designation_from_the_list_and_changing_it_replaces_the_old_one()
    {
        using var setup = await SetUpAsync();
        var executive = await CreateAsync(setup.Admin, "Sales Executive");
        var coordinator = await CreateAsync(setup.Admin, "Sales Coordinator");

        var priya = await AddMemberAsync(setup.Admin, "Priya", executive.Id);
        var changed = await SetDesignationAsync(setup.Admin, priya, coordinator.Id);
        var list = (await (await setup.Admin.GetAsync("/api/members")).Content.ReadFromJsonAsync<MembersResponse>(ApiClient.Json))!;

        priya.Designation.Should().Be("Sales Executive");
        changed.Should().Match<MemberDetail>(member => member.DesignationId == coordinator.Id && member.Designation == "Sales Coordinator");
        list.Members.Single(member => member.Id == priya.Id).Designation.Should().Be("Sales Coordinator");
        list.Designations.Select(designation => designation.Name).Should().Equal("Sales Coordinator", "Sales Executive");
        changed.Changes.Single(change => change.Kind == MemberChangeKind.DetailsEdited).Items.Should().ContainSingle()
            .Which.Should().Be(new MemberChangeItem("designation", "Sales Executive", "Sales Coordinator"));
        (await SetDesignationAsync(setup.Admin, changed, null)).Designation.Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-4")]
    public async Task A_designation_people_have_can_be_deleted_and_leaves_them_without_one()
    {
        using var setup = await SetUpAsync();
        var executive = await CreateAsync(setup.Admin, "Sales Executive");
        var priya = await AddMemberAsync(setup.Admin, "Priya", executive.Id);
        await AddMemberAsync(setup.Admin, "Vikram", executive.Id);

        var before = await ReadAsync(await setup.Admin.GetAsync("/api/designations"));
        var after = await ReadAsync(await setup.Admin.DeleteAsync($"/api/designations/{executive.Id}"));

        before.Designations.Single().People.Should().Be(2);
        after.Designations.Should().BeEmpty();
        (await DetailAsync(setup.Admin, priya.Id)).Designation.Should().BeNull();
        await CreateAsync(setup.Admin, "Sales Executive");
    }

    [Fact, Trait("AC", "REQ-SETUP-008 AC-8")]
    public async Task Every_change_to_a_designation_or_a_persons_designation_is_audited()
    {
        using var setup = await SetUpAsync();
        var designation = await CreateAsync(setup.Admin, "SE");
        await setup.Admin.PutAsync($"/api/designations/{designation.Id}", new { name = "Sales Executive" });
        var priya = await AddMemberAsync(setup.Admin, "Priya", null);
        await SetDesignationAsync(setup.Admin, priya, designation.Id);
        await setup.Admin.DeleteAsync($"/api/designations/{designation.Id}");
        await using var connection = await database.OpenSuperuserConnectionAsync();

        var actions = await Sql.ScalarAsync<string>(
            connection,
            """
            select string_agg(action, ',' order by created_at, action) from audit_log
              where tenant_id = @tenant and (entity_type = 'designation' or action = 'member.updated')
            """,
            ("tenant", setup.Company.TenantId));

        actions!.Split(',').Should().BeEquivalentTo("designation.created", "designation.renamed", "member.updated", "designation.deleted");
    }

    [Fact]
    public async Task Another_companys_designation_is_not_found_and_cannot_be_given()
    {
        using var setup = await SetUpAsync();
        using var other = await SetUpAsync();
        var theirs = await CreateAsync(other.Admin, "Theirs");

        var rename = await setup.Admin.PutAsync($"/api/designations/{theirs.Id}", new { name = "Mine" });
        var delete = await setup.Admin.DeleteAsync($"/api/designations/{theirs.Id}");
        var give = await setup.Admin.PostAsync(
            "/api/members", new { name = "Priya", email = "priya@example.com", designationId = theirs.Id });

        rename.StatusCode.Should().Be(HttpStatusCode.NotFound);
        delete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        give.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await give.Content.ReadAsStringAsync()).Should().Contain(MemberEndpoints.DesignationMessage);
        (await ReadAsync(await other.Admin.GetAsync("/api/designations"))).Designations.Single().Name.Should().Be("Theirs");
    }
}