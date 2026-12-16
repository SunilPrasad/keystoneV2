using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Settings;

public sealed class CompanyCalendarTests
{
    private static readonly TimeZoneInfo India = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");

    [Theory, Trait("AC", "REQ-SETUP-001 AC-5")]
    [InlineData(2027, 3, 31, 23, 30, 2027, 4, 1)]
    [InlineData(2027, 3, 31, 18, 0, 2027, 3, 31)]
    [InlineData(2027, 3, 31, 18, 30, 2027, 4, 1)]
    public void Today_is_the_date_in_the_company_time_zone(
        int y, int m, int d, int hour, int minute, int expectedYear, int expectedMonth, int expectedDay)
    {
        var utc = new DateTimeOffset(y, m, d, hour, minute, 0, TimeSpan.Zero);

        CompanyCalendar.Today(utc, India).Should().Be(new DateOnly(expectedYear, expectedMonth, expectedDay));
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-5")]
    public void At_2330_utc_on_31_march_the_company_is_already_in_the_new_financial_year()
    {
        var today = CompanyCalendar.Today(new DateTimeOffset(2027, 3, 31, 23, 30, 0, TimeSpan.Zero), India);

        FinancialYear.For(today, 4).Label.Should().Be("FY 2027-28");
    }

    [Theory]
    [InlineData("Asia/Kolkata", true)]
    [InlineData("Europe/London", true)]
    [InlineData("Mars/Olympus", false)]
    [InlineData("", false)]
    public void Recognises_known_time_zones(string id, bool known)
    {
        CompanyCalendar.TryFindTimeZone(id, out _).Should().Be(known);
    }
}