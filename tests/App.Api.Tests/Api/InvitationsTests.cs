using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Invitations;
using App.Api.Features.Members;
using App.Api.Features.SignIn;
using App.Api.Tests.Database;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-005 Invite and sign in: invitations, the accept page and the Active switch.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class InvitationsTests(DatabaseFixture database) : IDisposable
{
    private const string NewPassword = "a-long-new-password";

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

    private static async Task<MemberDetail> AddMemberAsync(ApiClient admin, string name = "Riya Shah")
    {
        var response = await admin.PostAsync("/api/members", new { name, email = $"riya.{Guid.NewGuid():N}@example.com" });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json))!;
    }

    private static async Task<MemberAccessResponse> OkAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<MemberAccessResponse>(ApiClient.Json))!;
    }

    private static async Task ShouldBeAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
        (await ApiClient.DetailAsync(response)).Should().Be(detail);
    }

    private static async Task<MemberAccessResponse> InviteAsync(ApiClient admin, Guid memberId) =>
        await OkAsync(await admin.PostAsync($"/api/members/{memberId}/invitation"));

    private static async Task<HttpResponseMessage> AcceptAsync(ApiClient client, string token, string password = NewPassword) =>
        await client.PostAsync($"/api/invitations/{token}/accept", new { password });

    private async Task<IReadOnlyList<string>> AuditActionsAsync(TestCompany company, Guid memberId)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            "select action from audit_log where tenant_id = @tenant and entity_id = @member order by created_at, action", connection);
        command.Parameters.AddWithValue("tenant", company.TenantId);
        command.Parameters.AddWithValue("member", memberId);
        var actions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            actions.Add(reader.GetString(0));
        }

        return actions;
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-1")]
    public async Task Only_people_with_manage_logins_can_send_resend_or_cancel_invitations()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        var managerEmail = await setup.Company.AddMemberAsync(database, TestRoles.SeniorManager);
        using var manager = _api.CreateApiClient();
        await manager.SignInOkAsync(managerEmail, TestCompany.Password);
        using var anonymous = _api.CreateApiClient();

        await ShouldBeAsync(await manager.PostAsync($"/api/members/{member.Id}/invitation"), HttpStatusCode.Forbidden, InvitationEndpoints.DeniedMessage);
        await ShouldBeAsync(await manager.DeleteAsync($"/api/members/{member.Id}/invitation"), HttpStatusCode.Forbidden, InvitationEndpoints.DeniedMessage);
        await ShouldBeAsync(await manager.PutAsync($"/api/members/{member.Id}/active", new { active = false }), HttpStatusCode.Forbidden, InvitationEndpoints.DeniedMessage);
        (await anonymous.PostAsync($"/api/members/{member.Id}/invitation")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // A role a company makes with Manage logins can do it; the Admin always can.
        var loginManagerEmail = await setup.Company.AddMemberAsync(database, TestRoles.LoginManager);
        using var loginManager = _api.CreateApiClient();
        await loginManager.SignInOkAsync(loginManagerEmail, TestCompany.Password);
        (await InviteAsync(loginManager, member.Id)).Status.Should().Be(LoginStatus.Invited);
        (await OkAsync(await setup.Admin.DeleteAsync($"/api/members/{member.Id}/invitation"))).Status.Should().Be(LoginStatus.NotInvited);

        // Another company's member is not found.
        using var other = await SetUpAsync();
        await ShouldBeAsync(await other.Admin.PostAsync($"/api/members/{member.Id}/invitation"), HttpStatusCode.NotFound, InvitationEndpoints.NotFoundMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-2")]
    public async Task The_invitation_is_emailed_with_a_link_that_expires_after_the_company_setting()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);

        var sent = await InviteAsync(setup.Admin, member.Id);

        sent.InvitationExpiresAt.Should().Be(_api.Clock.Now.AddDays(7));
        var email = _api.Email.Sent.Single(message => message.To == member.Email);
        email.TextBody.Should().Contain("https://keystone.test/invitation/").And.Contain(member.Name);
        _api.Email.LastTokenFor(member.Email).Should().HaveLength(43);

        await using (var connection = await database.OpenSuperuserConnectionAsync())
        {
            await Sql.ExecuteAsync(
                connection, "update company_settings set invitation_expiry_days = 3 where tenant_id = @tenant", ("tenant", setup.Company.TenantId));
        }

        (await InviteAsync(setup.Admin, member.Id)).InvitationExpiresAt.Should().Be(_api.Clock.Now.AddDays(3));

        // Only the hash of the link is stored.
        await using var check = await database.OpenSuperuserConnectionAsync();
        var token = _api.Email.LastTokenFor(member.Email);
        (await Sql.CountAsync(check, "select count(*) from invitations where token_hash = @token", ("token", token))).Should().Be(0);
        (await Sql.CountAsync(check, "select count(*) from invitation_links where token_hash = @token", ("token", token))).Should().Be(0);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-2")]
    public async Task Nothing_is_saved_when_the_email_cannot_be_sent()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        _api.Email.Fail = true;

        var response = await setup.Admin.PostAsync($"/api/members/{member.Id}/invitation");

        await ShouldBeAsync(response, HttpStatusCode.ServiceUnavailable, InvitationEndpoints.NotSentMessage);
        var list = await (await setup.Admin.GetAsync("/api/members")).Content.ReadFromJsonAsync<MembersResponse>(ApiClient.Json);
        list!.Members.Single(row => row.Id == member.Id).SignIn.Status.Should().Be(LoginStatus.NotInvited);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-3"), Trait("AC", "REQ-SETUP-005 AC-4"), Trait("AC", "REQ-SETUP-005 AC-6")]
    public async Task The_invited_person_sets_a_password_for_their_own_email_and_can_then_sign_in()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        await InviteAsync(setup.Admin, member.Id);
        var token = _api.Email.LastTokenFor(member.Email);
        using var person = _api.CreateApiClient();

        var page = await (await person.GetAsync($"/api/invitations/{token}")).Content.ReadFromJsonAsync<InvitationResponse>(ApiClient.Json);
        page.Should().Be(new InvitationResponse(member.Name, member.Email, $"Company {setup.Company.TenantId:N}", 10));

        var tooShort = await AcceptAsync(person, token, "123456789");
        tooShort.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await tooShort.Content.ReadAsStringAsync()).Should().Contain("Choose a password of at least 10 characters.");

        // Accepting signs them in, with no roster line (AC-6).
        (await AcceptAsync(person, token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await person.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        using var later = _api.CreateApiClient();
        await later.SignInOkAsync(member.Email, NewPassword);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-5")]
    public async Task A_link_works_once_and_resending_or_cancelling_stops_the_old_one()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        using var person = _api.CreateApiClient();

        await InviteAsync(setup.Admin, member.Id);
        var first = _api.Email.LastTokenFor(member.Email);
        await InviteAsync(setup.Admin, member.Id);
        var second = _api.Email.LastTokenFor(member.Email);
        await ShouldBeAsync(await AcceptAsync(person, first), HttpStatusCode.NotFound, InvitationEndpoints.LinkMessage);

        await OkAsync(await setup.Admin.DeleteAsync($"/api/members/{member.Id}/invitation"));
        await ShouldBeAsync(await person.GetAsync($"/api/invitations/{second}"), HttpStatusCode.NotFound, InvitationEndpoints.LinkMessage);

        await InviteAsync(setup.Admin, member.Id);
        var third = _api.Email.LastTokenFor(member.Email);
        (await AcceptAsync(person, third)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var again = _api.CreateApiClient();
        await ShouldBeAsync(await AcceptAsync(again, third, "another-long-password"), HttpStatusCode.NotFound, InvitationEndpoints.LinkMessage);

        // Once joined there is nothing to send.
        await ShouldBeAsync(
            await setup.Admin.PostAsync($"/api/members/{member.Id}/invitation"), HttpStatusCode.Conflict, InvitationEndpoints.AlreadyJoinedMessage(member.Name));
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-2"), Trait("AC", "REQ-SETUP-005 AC-5")]
    public async Task An_expired_link_does_not_work_and_shows_as_expired()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        await InviteAsync(setup.Admin, member.Id);
        var token = _api.Email.LastTokenFor(member.Email);

        _api.Clock.Advance(TimeSpan.FromDays(7));
        await setup.Admin.SignInOkAsync(setup.Company.AdminEmail, TestCompany.Password);

        using var person = _api.CreateApiClient();
        await ShouldBeAsync(await AcceptAsync(person, token), HttpStatusCode.NotFound, InvitationEndpoints.LinkMessage);
        var detail = await (await setup.Admin.GetAsync($"/api/members/{member.Id}")).Content.ReadFromJsonAsync<MemberDetail>(ApiClient.Json);
        detail!.SignIn.Status.Should().Be(LoginStatus.Expired);
        (await InviteAsync(setup.Admin, member.Id)).Status.Should().Be(LoginStatus.Invited);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-7")]
    public async Task An_inactive_member_cannot_sign_in_and_their_sessions_stop_until_made_active_again()
    {
        using var setup = await SetUpAsync();
        var email = await setup.Company.AddMemberAsync(database, null);
        using var person = _api.CreateApiClient();
        await person.SignInOkAsync(email, TestCompany.Password);
        var memberId = await MemberIdAsync(setup.Company, email);

        (await OkAsync(await setup.Admin.PutAsync($"/api/members/{memberId}/active", new { active = false }))).IsActive.Should().BeFalse();

        (await person.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var retry = _api.CreateApiClient();
        await ShouldBeAsync(await retry.SignInAsync(email, TestCompany.Password), HttpStatusCode.Forbidden, SignInEndpoints.InactiveMessage);
        await ShouldBeAsync(
            await setup.Admin.PostAsync($"/api/members/{memberId}/invitation"), HttpStatusCode.Conflict, InvitationEndpoints.InactiveMessage("Sam Member"));

        (await OkAsync(await setup.Admin.PutAsync($"/api/members/{memberId}/active", new { active = true }))).IsActive.Should().BeTrue();
        await retry.SignInOkAsync(email, TestCompany.Password);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-7")]
    public async Task Nobody_makes_themselves_inactive_and_the_last_active_admin_stays_active()
    {
        using var setup = await SetUpAsync();
        var loginManagerEmail = await setup.Company.AddMemberAsync(database, TestRoles.LoginManager);
        using var loginManager = _api.CreateApiClient();
        await loginManager.SignInOkAsync(loginManagerEmail, TestCompany.Password);

        await ShouldBeAsync(
            await setup.Admin.PutAsync($"/api/members/{setup.Company.AdminMemberId}/active", new { active = false }),
            HttpStatusCode.Forbidden,
            InvitationEndpoints.OwnAccessMessage);
        await ShouldBeAsync(
            await loginManager.PutAsync($"/api/members/{setup.Company.AdminMemberId}/active", new { active = false }),
            HttpStatusCode.Conflict,
            InvitationEndpoints.LastAdminMessage);

        // With a second active Admin, the first can be switched off.
        var secondAdmin = await setup.Company.AddMemberAsync(database, null);
        await GiveAdminAsync(setup.Company, await MemberIdAsync(setup.Company, secondAdmin));
        (await OkAsync(await loginManager.PutAsync($"/api/members/{setup.Company.AdminMemberId}/active", new { active = false })))
            .IsActive.Should().BeFalse();
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-8")]
    public async Task An_email_belongs_to_one_company()
    {
        using var first = await SetUpAsync();
        using var second = await SetUpAsync();
        var invited = await AddMemberAsync(first.Admin);
        await InviteAsync(first.Admin, invited.Id);

        foreach (var email in new[] { first.Company.AdminEmail, invited.Email.ToUpperInvariant() })
        {
            await ShouldBeAsync(
                await second.Admin.PostAsync("/api/members", new { name = "Someone", email }),
                HttpStatusCode.Conflict,
                InvitationEndpoints.EmailElsewhereMessage);
        }

        var member = await AddMemberAsync(second.Admin);
        await ShouldBeAsync(
            await second.Admin.PutAsync($"/api/members/{member.Id}", new { member.Name, email = first.Company.AdminEmail }),
            HttpStatusCode.Conflict,
            InvitationEndpoints.EmailElsewhereMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-4")]
    public async Task The_sign_in_email_is_fixed_once_joined_and_changing_it_before_stops_the_link()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        await InviteAsync(setup.Admin, member.Id);
        var token = _api.Email.LastTokenFor(member.Email);

        var moved = await setup.Admin.PutAsync($"/api/members/{member.Id}", new { member.Name, email = $"new.{Guid.NewGuid():N}@example.com" });
        moved.StatusCode.Should().Be(HttpStatusCode.OK);
        using var person = _api.CreateApiClient();
        await ShouldBeAsync(await AcceptAsync(person, token), HttpStatusCode.NotFound, InvitationEndpoints.LinkMessage);

        var joinedEmail = await setup.Company.AddMemberAsync(database, null);
        var joinedId = await MemberIdAsync(setup.Company, joinedEmail);
        await ShouldBeAsync(
            await setup.Admin.PutAsync($"/api/members/{joinedId}", new { name = "Sam Member", email = $"other.{Guid.NewGuid():N}@example.com" }),
            HttpStatusCode.Conflict,
            MemberEndpoints.JoinedEmailMessage("Sam Member"));
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-1"), Trait("AC", "REQ-SETUP-005 AC-11")]
    public async Task The_member_list_shows_status_active_and_last_sign_in()
    {
        using var setup = await SetUpAsync();
        var invited = await AddMemberAsync(setup.Admin, "Invited Person");
        var notInvited = await AddMemberAsync(setup.Admin, "New Person");
        await InviteAsync(setup.Admin, invited.Id);

        var list = await (await setup.Admin.GetAsync("/api/members")).Content.ReadFromJsonAsync<MembersResponse>(ApiClient.Json);

        list!.CanManageLogins.Should().BeTrue();
        list.Members.Single(row => row.Id == invited.Id).SignIn.Status.Should().Be(LoginStatus.Invited);
        list.Members.Single(row => row.Id == notInvited.Id).SignIn
            .Should().Be(new MemberSignIn(true, LoginStatus.NotInvited, null, null));
        list.Members.Single(row => row.Id == setup.Company.AdminMemberId).SignIn
            .Should().Be(new MemberSignIn(true, LoginStatus.Joined, _api.Clock.Now, null));
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-9")]
    public async Task An_unknown_email_gets_the_usual_incorrect_message()
    {
        using var person = _api.CreateApiClient();

        await ShouldBeAsync(
            await person.SignInAsync($"nobody.{Guid.NewGuid():N}@example.com", TestCompany.Password),
            HttpStatusCode.Unauthorized,
            SignInEndpoints.IncorrectMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-005 AC-12")]
    public async Task Invitations_and_the_active_switch_are_in_the_audit_log()
    {
        using var setup = await SetUpAsync();
        var member = await AddMemberAsync(setup.Admin);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));

        await InviteAsync(setup.Admin, member.Id);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await InviteAsync(setup.Admin, member.Id);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await OkAsync(await setup.Admin.DeleteAsync($"/api/members/{member.Id}/invitation"));
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await InviteAsync(setup.Admin, member.Id);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        using var person = _api.CreateApiClient();
        (await AcceptAsync(person, _api.Email.LastTokenFor(member.Email))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await OkAsync(await setup.Admin.PutAsync($"/api/members/{member.Id}/active", new { active = false }));
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await OkAsync(await setup.Admin.PutAsync($"/api/members/{member.Id}/active", new { active = true }));

        (await AuditActionsAsync(setup.Company, member.Id)).Should().Equal(
            "member.created",
            "invitation.sent",
            "invitation.resent",
            "invitation.cancelled",
            "invitation.sent",
            "invitation.accepted",
            "member.deactivated",
            "member.activated");
    }

    private async Task<Guid> MemberIdAsync(TestCompany company, string email)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        return await Sql.ScalarAsync<Guid>(
            connection, "select id from members where tenant_id = @tenant and email = @email", ("tenant", company.TenantId), ("email", email));
    }

    private async Task GiveAdminAsync(TestCompany company, Guid memberId)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await Sql.ExecuteAsync(
            connection,
            "insert into role_members (tenant_id, role_id, member_id) select @tenant, id, @member from roles where tenant_id = @tenant and is_admin",
            ("tenant", company.TenantId),
            ("member", memberId));
    }
}