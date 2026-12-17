using System.Net;
using System.Net.Http.Json;

using App.Api.Features.SignIn;
using App.Api.Tests.Database;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-PLAT-003 Sign-in foundation.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class SignInTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    [Fact, Trait("AC", "REQ-PLAT-003 AC-1")]
    public async Task A_member_signs_in_with_email_and_password_ignoring_capitals_and_spaces()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();

        var signIn = await client.SignInAsync($"  {company.AdminEmail.ToUpperInvariant()} ", TestCompany.Password);
        var me = await client.GetAsync("/api/auth/me");

        signIn.StatusCode.Should().Be(HttpStatusCode.NoContent);
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = (await me.Content.ReadFromJsonAsync<MeResponse>(ApiClient.Json))!;
        body.MemberId.Should().Be(company.AdminMemberId);
        body.Permissions.Should().ContainKey("settings.manage").WhoseValue.Should().Be(App.Domain.Security.PermissionScope.Company);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-2")]
    public async Task A_wrong_password_and_an_unknown_email_get_the_same_message()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();

        var wrongPassword = await client.SignInAsync(company.AdminEmail, "not-the-password");
        var unknownEmail = await client.SignInAsync("nobody@example.com", TestCompany.Password);

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        unknownEmail.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ApiClient.DetailAsync(wrongPassword)).Should().Be("Email or password is incorrect.");
        (await ApiClient.DetailAsync(unknownEmail)).Should().Be("Email or password is incorrect.");
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-3")]
    public async Task Five_wrong_passwords_lock_the_login_for_15_minutes()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            (await client.SignInAsync(company.AdminEmail, "wrong")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var fifth = await client.SignInAsync(company.AdminEmail, "wrong");
        var rightPasswordWhileLocked = await client.SignInAsync(company.AdminEmail, TestCompany.Password);
        _api.Clock.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        var afterLock = await client.SignInAsync(company.AdminEmail, TestCompany.Password);

        fifth.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await ApiClient.DetailAsync(fifth)).Should().Be("Too many attempts. Try again in 15 minutes.");
        rightPasswordWhileLocked.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        afterLock.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-3")]
    public async Task A_successful_sign_in_resets_the_count()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            await client.SignInAsync(company.AdminEmail, "wrong");
        }

        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var afterReset = await client.SignInAsync(company.AdminEmail, "wrong");

        afterReset.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-4")]
    public async Task A_session_ends_after_7_days_without_activity_and_activity_extends_it()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();
        var signIn = await client.SignInAsync(company.AdminEmail, TestCompany.Password);

        // The cookie is kept when the browser closes: it carries an expiry.
        signIn.Headers.GetValues("Set-Cookie").Should().Contain(cookie => cookie.StartsWith("__Host-keystone-session=", StringComparison.Ordinal)
            && cookie.Contains("expires=", StringComparison.OrdinalIgnoreCase));

        _api.Clock.Advance(TimeSpan.FromDays(6));
        var stillActive = await client.GetAsync("/api/auth/me");
        _api.Clock.Advance(TimeSpan.FromDays(6));
        var extended = await client.GetAsync("/api/auth/me");
        _api.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromMinutes(1));
        var idle = await client.GetAsync("/api/auth/me");

        stillActive.StatusCode.Should().Be(HttpStatusCode.OK);
        extended.StatusCode.Should().Be(HttpStatusCode.OK);
        idle.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-5")]
    public async Task After_sign_out_the_old_cookie_no_longer_works()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();
        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var oldCookie = client.SessionCookie!;

        var signOut = await client.PostAsync("/api/auth/sign-out");
        using var replay = _api.CreateApiClient();
        replay.UseSessionCookie(oldCookie);
        var replayed = await replay.GetAsync("/api/auth/me");

        signOut.StatusCode.Should().Be(HttpStatusCode.NoContent);
        replayed.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory, Trait("AC", "REQ-PLAT-003 AC-6")]
    [InlineData("/api/auth/me")]
    [InlineData("/api/company/summary")]
    [InlineData("/api/company/settings")]
    public async Task Every_endpoint_but_sign_in_needs_a_signed_in_member(string path)
    {
        using var client = _api.CreateApiClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-7")]
    public async Task A_change_without_the_anti_forgery_header_is_refused()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();
        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);

        var response = await client.SendAsync(HttpMethod.Post, "/api/auth/sign-out", withAntiforgery: false);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await client.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-8")]
    public async Task Only_a_salted_hash_of_the_password_is_stored()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        await using var connection = await database.OpenSuperuserConnectionAsync();

        var hash = await Sql.ScalarAsync<string>(
            connection, "select password_hash from logins where member_id = @member", ("member", company.AdminMemberId));

        hash.Should().NotContain(TestCompany.Password);
        hash.Should().NotBe(TestCompany.Hash(TestCompany.Password), "each hash has its own salt");
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-9"), Trait("AC", "REQ-SETUP-004 AC-2")]
    public async Task The_setup_command_creates_the_company_its_admin_role_and_its_first_admin()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now, "  Lisa Home Solutions ");
        await using var connection = await database.OpenSuperuserConnectionAsync();

        var roles = await Sql.ScalarAsync<string>(
            connection,
            "select string_agg(name, ',') from roles where tenant_id = @tenant",
            ("tenant", company.TenantId));
        var adminInAdminRole = await Sql.CountAsync(
            connection,
            """
            select count(*) from role_members link join roles role
              on role.tenant_id = link.tenant_id and role.id = link.role_id
            where link.member_id = @member and role.is_admin
            """,
            ("member", company.AdminMemberId));
        var rosterLines = await Sql.CountAsync(
            connection, "select count(*) from roster where member_id = @member", ("member", company.AdminMemberId));
        var name = await Sql.ScalarAsync<string>(
            connection, "select name from company_settings where tenant_id = @tenant", ("tenant", company.TenantId));

        roles.Should().Be("Admin", "REQ-SETUP-004 AC-2: a company starts with the Admin role only");
        adminInAdminRole.Should().Be(1);
        rosterLines.Should().Be(0);
        name.Should().Be("Lisa Home Solutions");
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-10")]
    public async Task Sign_in_sign_out_and_lockout_are_written_to_the_company_audit_log()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();
        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        await client.PostAsync("/api/auth/sign-out");
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            await client.SignInAsync(company.AdminEmail, "wrong");
        }

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var actions = await Sql.ScalarAsync<string>(
            connection,
            "select string_agg(action, ',') from audit_log where tenant_id = @tenant and action like 'login.%'",
            ("tenant", company.TenantId));
        var mentionsPassword = await Sql.CountAsync(
            connection,
            "select count(*) from audit_log where tenant_id = @tenant and (after::text like '%' || @password || '%')",
            ("tenant", company.TenantId),
            ("password", TestCompany.Password));

        actions!.Split(',').Should().BeEquivalentTo("login.signed_in", "login.signed_out", "login.locked");
        mentionsPassword.Should().Be(0);
    }

    [Fact, Trait("AC", "REQ-PLAT-003 AC-11")]
    public async Task The_last_sign_in_time_is_saved_on_the_member()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        using var client = _api.CreateApiClient();

        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var lastLogin = await Sql.ScalarAsync<DateTime>(
            connection, "select last_login_at from members where id = @member", ("member", company.AdminMemberId));
        lastLogin.Should().Be(_api.Clock.Now.UtcDateTime);
    }
}