namespace App.Api.Features.Company;

/// <summary>For the page header: every signed-in member sees this (REQ-SETUP-001 AC-1).</summary>
public sealed record CompanySummaryResponse(string Name, string FinancialYear, string CurrentMonth);

public sealed record WeeklyOffChangeResponse(string FromMonth, DayOfWeek? Day);

public sealed record CompanySettingsResponse(
    string Name,
    string TimeZone,
    int FinancialYearStartMonth,
    bool FinancialYearLocked,
    string CurrentFinancialYear,
    string CurrentMonth,
    DayOfWeek? WeeklyOffDay,
    IReadOnlyList<WeeklyOffChangeResponse> UpcomingWeeklyOffChanges);

/// <summary>Exactly the fields a client may change. WeeklyOffFromMonth is "yyyy-MM".</summary>
public sealed record UpdateCompanySettingsRequest(
    string? Name,
    string? TimeZone,
    int FinancialYearStartMonth,
    DayOfWeek? WeeklyOffDay,
    string? WeeklyOffFromMonth);