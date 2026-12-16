using App.Domain.Settings;

using FluentAssertions;

namespace App.Domain.Tests.Settings;

public sealed class CompanyNameRulesTests
{
    [Theory, Trait("AC", "REQ-SETUP-001 AC-2")]
    [InlineData("  Lisa Home Solutions  ", "Lisa Home Solutions")]
    [InlineData("A", "A")]
    public void Trims_spaces(string input, string expected)
    {
        CompanyNameRules.Normalise(input).Should().Be(expected);
    }

    [Theory, Trait("AC", "REQ-SETUP-001 AC-2")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Refuses_a_blank_name(string? input)
    {
        CompanyNameRules.Normalise(input).Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-001 AC-2")]
    public void Refuses_a_name_over_200_characters()
    {
        CompanyNameRules.Normalise(new string('x', 200)).Should().HaveLength(200);
        CompanyNameRules.Normalise(new string('x', 201)).Should().BeNull();
    }
}