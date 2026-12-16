using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class MemberRulesTests
{
    [Theory, Trait("AC", "REQ-SETUP-003 AC-3")]
    [InlineData("2026-04-01", true)]
    [InlineData("2026-04-15", false)]
    public void Members_join_on_the_first_of_a_month(string date, bool valid)
    {
        MemberRules.IsValidJoinDate(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);
    }

    [Theory, Trait("AC", "REQ-SETUP-003 AC-5")]
    [InlineData("2026-11-30", true)]
    [InlineData("2026-11-29", false)]
    [InlineData("2028-02-29", true)]
    [InlineData("2027-02-28", true)]
    public void Members_leave_on_the_last_day_of_a_month(string date, bool valid)
    {
        MemberRules.IsValidLeaveDate(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);
    }

    [Theory]
    [InlineData(" rahul@example.com ", "rahul@example.com")]
    [InlineData("rahul@example", null)]
    [InlineData("rahul example.com", null)]
    [InlineData("", null)]
    public void An_email_is_required_and_must_look_like_one(string input, string? expected)
    {
        MemberRules.NormaliseEmail(input).Should().Be(expected);
    }
}
public sealed class MemberStatusTests
{
    [Theory, Trait("AC", "REQ-SETUP-003b AC-2")]
    [InlineData(null, MemberStatus.Working)]
    [InlineData("2026-12-31", MemberStatus.Leaving)]
    [InlineData("2027-03-31", MemberStatus.Leaving)]
    [InlineData("2026-11-30", MemberStatus.Left)]
    public void Status_follows_the_leaving_date(string? leftDate, MemberStatus expected)
    {
        var date = leftDate is null ? (DateOnly?)null : DateOnly.Parse(leftDate, System.Globalization.CultureInfo.InvariantCulture);

        MemberRules.StatusFor(date, App.Domain.Common.MonthKey.Parse("2026-12")).Should().Be(expected);
    }
}