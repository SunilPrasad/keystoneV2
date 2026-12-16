using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class OrganisationNameRulesTests
{
    [Theory, Trait("AC", "REQ-SETUP-002 AC-2")]
    [InlineData("  Rentals  ", "Rentals")]
    [InlineData("Pod A", "Pod A")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void Names_are_trimmed_and_cannot_be_blank(string? input, string? expected)
    {
        OrganisationNameRules.Normalise(input).Should().Be(expected);
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public void Names_are_at_most_100_characters()
    {
        OrganisationNameRules.Normalise(new string('a', 100)).Should().HaveLength(100);
        OrganisationNameRules.Normalise(new string('a', 101)).Should().BeNull();
    }

    [Fact, Trait("AC", "REQ-SETUP-002 AC-2")]
    public void Names_that_differ_only_in_capitals_are_the_same()
    {
        OrganisationNameRules.SameName("Rentals", "rentals").Should().BeTrue();
        OrganisationNameRules.SameName("Pod A", "Pod B").Should().BeFalse();
    }

    [Theory, Trait("AC", "REQ-SETUP-002 AC-6")]
    [InlineData(1, "1 person")]
    [InlineData(3, "3 people")]
    public void People_are_counted_in_words(int count, string expected)
    {
        OrganisationNameRules.People(count).Should().Be(expected);
    }
}