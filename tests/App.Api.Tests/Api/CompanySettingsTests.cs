using System.Net;
using System.Net.Http.Json;

using App.Api.Features.Company;
using App.Api.Tests.Database;

using FluentAssertions;

namespace App.Api.Tests.Api;

/// <summary>REQ-SETUP-001 Company settings.</summary>
[Collection(DatabaseCollection.Name)]
public sealed class CompanySettingsTests(DatabaseFixture database) : IDisposable
{
    private readonly ApiFactory _api = new(database);

    public void Dispose() => _api.Dispose();

    private static object Update(
        string name = "Lisa Home Solutions",
        string timeZone = "Asia/Kolkata",
        int startMonth = 4,
        DayOfWeek? weeklyOff = DayOfWeek.Tuesday,
        string fromMonth = "2026-12") =>
        new { name, timeZone, financialYearStartMonth = startMonth, weeklyOffDay = weeklyOff?.ToString(), weeklyOffFromMonth = fromMonth };

    private TestCompany? _company;

    // Months later the old session has timed out (8 hours idle), so these tests sign in again.
    private Task<string> CompanyAdminEmailAsync() => Task.FromResult(_company!.AdminEmail);

    private async Task<(TestCompany Company, ApiClient Admin)> SignedInAdminAsync()
    {
        var company = _company = await TestCompany.CreateAsync(database, _api.Clock.Now, "Lisa Home Solutions");
        var client = _api.CreateApiClient();
        await client.SignInOkAsync(company.AdminEmail, TestCompany.Password);
        return (company, client);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-1")]
    public async Task Any_member_sees_the_name_and_financial_year_but_only_settings_managers_open_the_settings()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var _ = admin;
        var seEmail = await company.AddMemberAsync(database, "SE");
        using var se = _api.CreateApiClient();
        await se.SignInOkAsync(seEmail, TestCompany.Password);

        var summary = await se.GetAsync("/api/company/summary");
        var read = await se.GetAsync("/api/company/settings");
        var save = await se.PutAsync("/api/company/settings", Update(name: "Taken over"));
        var adminRead = await admin.GetAsync("/api/company/settings");

        summary.StatusCode.Should().Be(HttpStatusCode.OK);
        (await summary.Content.ReadFromJsonAsync<CompanySummaryResponse>(ApiClient.Json)).Should().Be(
            new CompanySummaryResponse("Lisa Home Solutions", "FY 2026-27", "2026-12"));
        read.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        save.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ApiClient.DetailAsync(save)).Should().Be("You don't have permission to change company settings.");
        adminRead.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-1")]
    public async Task A_company_sees_only_its_own_settings()
    {
        var other = await TestCompany.CreateAsync(database, _api.Clock.Now, "Other Company");
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var settings = await (await admin.GetAsync("/api/company/settings")).Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json);

        settings!.Name.Should().Be("Lisa Home Solutions");
        other.TenantId.Should().NotBeEmpty();
    }

    [Theory, Trait("AC", "REQ-SETUP-001 AC-2")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task The_company_name_cannot_be_blank(string name)
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var response = await admin.PutAsync("/api/company/settings", Update(name: name));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiClient.DetailAsync(response)).Should().Be("Enter the company name.");
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-2")]
    public async Task Spaces_around_the_name_are_removed()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var response = await admin.PutAsync("/api/company/settings", Update(name: "  LHS Rentals  "));

        (await response.Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json))!.Name.Should().Be("LHS Rentals");
    }

    [Theory, Trait("AC", "REQ-SETUP-001 AC-3")]
    [InlineData(4, "FY 2026-27")]
    [InlineData(1, "FY 2026")]
    [InlineData(10, "FY 2026-27")]
    public async Task The_financial_year_follows_the_start_month(int startMonth, string expected)
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        await admin.PutAsync("/api/company/settings", Update(startMonth: startMonth));
        var summary = await (await admin.GetAsync("/api/company/summary")).Content.ReadFromJsonAsync<CompanySummaryResponse>(ApiClient.Json);

        summary!.FinancialYear.Should().Be(expected);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-4")]
    public async Task The_financial_year_start_cannot_change_once_targets_or_deals_exist()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;
        _api.FinancialYearLock.Locked = true;

        var change = await admin.PutAsync("/api/company/settings", Update(startMonth: 1));
        var otherChange = await admin.PutAsync("/api/company/settings", Update(name: "Renamed"));
        var settings = await (await admin.GetAsync("/api/company/settings")).Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json);

        change.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiClient.DetailAsync(change)).Should().Be("The financial year can't be changed after targets or deals are recorded.");
        otherChange.StatusCode.Should().Be(HttpStatusCode.OK);
        settings!.FinancialYearLocked.Should().BeTrue();
        settings.FinancialYearStartMonth.Should().Be(4);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-5")]
    public async Task Today_follows_the_company_time_zone()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        _api.Clock.Now = new DateTimeOffset(2027, 3, 31, 23, 30, 0, TimeSpan.Zero);
        await admin.SignInOkAsync((await CompanyAdminEmailAsync()), TestCompany.Password);
        var summary = await (await admin.GetAsync("/api/company/summary")).Content.ReadFromJsonAsync<CompanySummaryResponse>(ApiClient.Json);

        summary.Should().Be(new CompanySummaryResponse("Lisa Home Solutions", "FY 2027-28", "2027-04"));
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-6")]
    public async Task A_new_company_starts_with_tuesday()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var settings = await (await admin.GetAsync("/api/company/settings")).Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json);

        settings!.WeeklyOffDay.Should().Be(DayOfWeek.Tuesday);
        settings.TimeZone.Should().Be("Asia/Kolkata");
        settings.FinancialYearStartMonth.Should().Be(4);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-7")]
    public async Task A_weekly_off_change_applies_from_the_chosen_month_and_earlier_months_keep_the_old_day()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var saved = await admin.PutAsync("/api/company/settings", Update(weeklyOff: DayOfWeek.Sunday, fromMonth: "2027-01"));
        var december = await saved.Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json);
        _api.Clock.Now = new DateTimeOffset(2027, 1, 10, 6, 0, 0, TimeSpan.Zero);
        await admin.SignInOkAsync((await CompanyAdminEmailAsync()), TestCompany.Password);
        var january = await (await admin.GetAsync("/api/company/settings")).Content.ReadFromJsonAsync<CompanySettingsResponse>(ApiClient.Json);

        december!.WeeklyOffDay.Should().Be(DayOfWeek.Tuesday);
        december.UpcomingWeeklyOffChanges.Should().Equal(new WeeklyOffChangeResponse("2027-01", DayOfWeek.Sunday));
        january!.WeeklyOffDay.Should().Be(DayOfWeek.Sunday);
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-7")]
    public async Task A_weekly_off_change_cannot_start_in_a_past_month()
    {
        var (_, admin) = await SignedInAdminAsync();
        using var __ = admin;

        var response = await admin.PutAsync("/api/company/settings", Update(weeklyOff: DayOfWeek.Sunday, fromMonth: "2026-11"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiClient.DetailAsync(response)).Should().Be("A weekly off day change can't start in a past month.");
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-8")]
    public async Task Every_save_is_audited_with_before_and_after_and_a_save_without_changes_is_not()
    {
        var (company, admin) = await SignedInAdminAsync();
        using var __ = admin;

        await admin.PutAsync("/api/company/settings", Update());
        await admin.PutAsync("/api/company/settings", Update(name: "LHS"));

        await using var connection = await database.OpenSuperuserConnectionAsync();
        var entries = await Sql.CountAsync(
            connection,
            "select count(*) from audit_log where tenant_id = @tenant and action = 'company_settings.updated'",
            ("tenant", company.TenantId));
        var before = await Sql.ScalarAsync<string>(
            connection,
            "select before::jsonb ->> 'name' from audit_log where tenant_id = @tenant and action = 'company_settings.updated'",
            ("tenant", company.TenantId));
        var after = await Sql.ScalarAsync<string>(
            connection,
            "select after::jsonb ->> 'name' from audit_log where tenant_id = @tenant and action = 'company_settings.updated'",
            ("tenant", company.TenantId));
        var by = await Sql.ScalarAsync<Guid>(
            connection,
            "select created_by from audit_log where tenant_id = @tenant and action = 'company_settings.updated'",
            ("tenant", company.TenantId));

        entries.Should().Be(1);
        before.Should().Be("Lisa Home Solutions");
        after.Should().Be("LHS");
        by.Should().Be(company.AdminMemberId);
    }
}