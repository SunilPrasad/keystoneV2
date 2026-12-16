namespace App.Domain.Settings;

/// <summary>
/// The settings a new company starts with. They are only starting values: every company can change them
/// (REQ-SETUP-001). Kept in one place so no other code repeats them.
/// </summary>
public static class CompanyDefaults
{
    public const string TimeZoneId = "Asia/Kolkata";

    public const int FinancialYearStartMonth = 4;

    public const DayOfWeek WeeklyOffDay = DayOfWeek.Tuesday;
}