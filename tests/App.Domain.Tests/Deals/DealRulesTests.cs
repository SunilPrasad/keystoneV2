using App.Domain.Deals;

using FluentAssertions;

namespace App.Domain.Tests.Deals;

public sealed class DealRulesTests
{
    [Theory, Trait("AC", "REQ-DEAL-001 AC-3")]
    [InlineData(DealType.DirectPortfolio, 100)]
    [InlineData(DealType.DirectOpenMarket, 100)]
    [InlineData(DealType.Intake, 50)]
    [InlineData(DealType.Release, 50)]
    [InlineData(DealType.Service, 0)]
    public void Each_type_fills_in_its_share(DealType type, int share) =>
        DealRules.DefaultSharePercent(type).Should().Be(share);

    [Fact, Trait("AC", "REQ-DEAL-001 AC-3")]
    public void Net_is_gross_times_share() => DealRules.Net(50_000m, 50m).Should().Be(25_000m);

    [Fact, Trait("AC", "REQ-DEAL-001 AC-3")]
    public void Net_is_rounded_to_the_paisa() => DealRules.Net(33_333.33m, 33.33m).Should().Be(11_110.00m);

    [Theory, Trait("AC", "REQ-DEAL-001 AC-3")]
    [InlineData(DealType.Intake, "0", true)]
    [InlineData(DealType.Intake, "50000.25", true)]
    [InlineData(DealType.Intake, "-1", false)]
    [InlineData(DealType.Intake, "10.555", false)]
    [InlineData(DealType.Service, "0", true)]
    [InlineData(DealType.Service, "1000", false)]
    public void Gross_is_zero_or_more_and_zero_for_service(DealType type, string gross, bool valid) =>
        DealRules.IsValidGross(type, decimal.Parse(gross, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);

    [Theory]
    [InlineData("0", true)]
    [InlineData("100", true)]
    [InlineData("37.5", true)]
    [InlineData("100.01", false)]
    [InlineData("-1", false)]
    [InlineData("12.345", false)]
    public void Share_is_zero_to_a_hundred(string share, bool valid) =>
        DealRules.IsValidSharePercent(decimal.Parse(share, System.Globalization.CultureInfo.InvariantCulture)).Should().Be(valid);

    [Theory, Trait("AC", "REQ-DEAL-001 AC-4")]
    [InlineData("2026-12-01", true)]
    [InlineData("2026-12-15", true)]
    [InlineData("2026-12-16", false)]
    [InlineData("2026-11-30", false)]
    public void A_deal_is_dated_this_month_up_to_today(string date, bool valid) =>
        DealRules.IsValidDealDate(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture), new DateOnly(2026, 12, 15)).Should().Be(valid);

    [Theory]
    [InlineData("  Flat 4B  ", "Flat 4B")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Text_is_trimmed_and_blank_is_empty(string? text, string? expected) =>
        DealRules.NormaliseText(text).Should().Be(expected);
}