using System.Net;
using System.Net.Http.Json;

using App.Api.Features.PasswordReset;
using App.Api.Tests.Database;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-006 Forgot password, and REQ-SETUP-007 signing out everywhere after a reset.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class PasswordResetTests(DatabaseFixture database) : IDisposable
{
    private const string NewPassword = "a-brand-new-password";
    private const string LinkSubject = "Reset your Keystone password";
    private const string ChangedSubject = "Your Keystone password was changed";

    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    private async Task<(TestCompany Company, string Email)> SetUpAsync()
    {
        var company = await TestCompany.CreateAsync(database, _api.Clock.Now);
        return (company, await company.AddMemberAsync(database, null));
    }

    private async Task<HttpResponseMessage> ForgotAsync(string email)
    {
        using var client = _api.CreateApiClient();
        return await client.PostAsync("/api/auth/forgot-password", new { email });
    }

    private static async Task<HttpResponseMessage> ResetAsync(ApiClient client, string token, string password = NewPassword) =>
        await client.PostAsync($"/api/auth/reset-password/{token}", new { password });

    private static async Task ShouldBeAsync(HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
        (await response.Content.ReadAsStringAsync()).Should().Contain(detail);
    }

    private async Task<IReadOnlyList<string>> AuditActionsAsync(TestCompany company)
    {
        await using var connection = await database.OpenSuperuserConnectionAsync();
        await using var command = new Npgsql.NpgsqlCommand(
            "select action from audit_log where tenant_id = @tenant and action like 'password_reset.%' order by created_at, action",
            connection);
        command.Parameters.AddWithValue("tenant", company.TenantId);
        var actions = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            actions.Add(reader.GetString(0));
        }

        return actions;
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-1"), Trait("AC", "REQ-SETUP-006 AC-2")]
    public async Task Every_email_gets_the_same_answer_and_only_an_active_member_gets_a_link()
    {
        var (company, email) = await SetUpAsync();
        var unknown = $"nobody.{Guid.NewGuid():N}@example.com";

        foreach (var address in new[] { email, unknown, email.ToUpperInvariant() })
        {
            var response = await ForgotAsync(address);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            (await response.Content.ReadFromJsonAsync<ForgotPasswordResponse>(ApiClient.Json))!.Message
                .Should().Be(PasswordResetEndpoints.SentMessage);
        }

        _api.Email.CountTo(email, LinkSubject).Should().Be(2);
        _api.Email.Sent.Should().NotContain(message => message.To == unknown);

        // An inactive member gets nothing either.
        using var admin = _api.CreateApiClient();
        await admin.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        var inactive = await company.AddMemberAsync(database, null);
        await using (var connection = await database.OpenSuperuserConnectionAsync())
        {
            await Sql.ExecuteAsync(connection, "update members set is_active = false where email = @email", ("email", inactive));
        }

        (await ForgotAsync(inactive)).StatusCode.Should().Be(HttpStatusCode.OK);
        _api.Email.CountTo(inactive, LinkSubject).Should().Be(0);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-3"), Trait("AC", "REQ-SETUP-006 AC-7")]
    public async Task The_link_sets_a_new_password_once_signs_in_and_says_so_by_email()
    {
        var (_, email) = await SetUpAsync();
        await ForgotAsync(email);
        var token = _api.Email.LastTokenFor(email);
        using var person = _api.CreateApiClient();

        var page = await (await person.GetAsync($"/api/auth/reset-password/{token}")).Content.ReadFromJsonAsync<PasswordResetResponse>(ApiClient.Json);
        page.Should().Be(new PasswordResetResponse(email, 10));

        (await ResetAsync(person, token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await person.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);
        _api.Email.CountTo(email, ChangedSubject).Should().Be(1);

        using var again = _api.CreateApiClient();
        await ShouldBeAsync(await ResetAsync(again, token, "yet-another-password"), HttpStatusCode.NotFound, PasswordResetEndpoints.LinkMessage);
        await again.SignInOkAsync(email, NewPassword);
        (await again.SignInAsync(email, TestCompany.Password)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-3")]
    public async Task The_link_expires_after_an_hour()
    {
        var (_, email) = await SetUpAsync();
        await ForgotAsync(email);
        var token = _api.Email.LastTokenFor(email);

        _api.Clock.Advance(TimeSpan.FromHours(1));

        using var person = _api.CreateApiClient();
        await ShouldBeAsync(await person.GetAsync($"/api/auth/reset-password/{token}"), HttpStatusCode.NotFound, PasswordResetEndpoints.LinkMessage);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-4")]
    public async Task Asking_again_stops_the_earlier_link()
    {
        var (_, email) = await SetUpAsync();
        await ForgotAsync(email);
        var first = _api.Email.LastTokenFor(email);
        await ForgotAsync(email);
        var second = _api.Email.LastTokenFor(email);
        using var person = _api.CreateApiClient();

        await ShouldBeAsync(await ResetAsync(person, first), HttpStatusCode.NotFound, PasswordResetEndpoints.LinkMessage);
        (await ResetAsync(person, second)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-5")]
    public async Task The_new_password_is_long_enough_and_not_the_current_one()
    {
        var (_, email) = await SetUpAsync();
        await ForgotAsync(email);
        var token = _api.Email.LastTokenFor(email);
        using var person = _api.CreateApiClient();

        await ShouldBeAsync(await ResetAsync(person, token, "123456789"), HttpStatusCode.BadRequest, PasswordResetEndpoints.PasswordMessage(10));
        await ShouldBeAsync(await ResetAsync(person, token, TestCompany.Password), HttpStatusCode.BadRequest, PasswordResetEndpoints.SameMessage);

        // Neither mistake used up the link.
        (await ResetAsync(person, token)).StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-6")]
    public async Task At_most_three_requests_an_hour_send_an_email()
    {
        var (_, email) = await SetUpAsync();

        for (var request = 0; request < 4; request++)
        {
            (await ForgotAsync(email)).StatusCode.Should().Be(HttpStatusCode.OK);
            _api.Clock.Advance(TimeSpan.FromMinutes(5));
        }

        _api.Email.CountTo(email, LinkSubject).Should().Be(3);

        _api.Clock.Advance(TimeSpan.FromMinutes(45));
        await ForgotAsync(email);
        _api.Email.CountTo(email, LinkSubject).Should().Be(4);
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-8")]
    public async Task Requests_and_resets_are_in_the_company_audit_log()
    {
        var (company, email) = await SetUpAsync();
        await ForgotAsync(email);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await ForgotAsync(email);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await ForgotAsync(email);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        await ForgotAsync(email);
        _api.Clock.Advance(TimeSpan.FromMinutes(1));
        using var person = _api.CreateApiClient();
        await ResetAsync(person, _api.Email.LastTokenFor(email));

        (await AuditActionsAsync(company)).Should().Equal(
            "password_reset.requested",
            "password_reset.requested",
            "password_reset.requested",
            "password_reset.refused",
            "password_reset.completed");
    }

    [Fact, Trait("AC", "REQ-SETUP-007 AC-1"), Trait("AC", "REQ-SETUP-007 AC-2")]
    public async Task A_reset_signs_the_member_out_everywhere_else()
    {
        var (company, email) = await SetUpAsync();
        using var laptop = _api.CreateApiClient();
        await laptop.SignInOkAsync(email, TestCompany.Password);
        using var phone = _api.CreateApiClient();
        await phone.SignInOkAsync(email, TestCompany.Password);

        await ForgotAsync(email);
        using var person = _api.CreateApiClient();
        (await ResetAsync(person, _api.Email.LastTokenFor(email))).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await laptop.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await phone.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await person.GetAsync("/api/auth/me")).StatusCode.Should().Be(HttpStatusCode.OK);

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var ended = await Sql.ScalarAsync<string>(
            connection,
            "select after::jsonb ->> 'sessionsEnded' from audit_log where tenant_id = @tenant and action = 'password_reset.completed'",
            ("tenant", company.TenantId));
        ended.Should().Be("2");
    }

    [Fact, Trait("AC", "REQ-SETUP-006 AC-3")]
    public async Task A_reset_also_unlocks_a_locked_login()
    {
        var (_, email) = await SetUpAsync();
        using var client = _api.CreateApiClient();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.SignInAsync(email, "wrong-password-here");
        }

        (await client.SignInAsync(email, TestCompany.Password)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        await ForgotAsync(email);
        using var person = _api.CreateApiClient();
        (await ResetAsync(person, _api.Email.LastTokenFor(email))).StatusCode.Should().Be(HttpStatusCode.NoContent);
        await client.SignInOkAsync(email, NewPassword);
    }
}