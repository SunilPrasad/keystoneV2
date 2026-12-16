using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class MemberRulesTests
{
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