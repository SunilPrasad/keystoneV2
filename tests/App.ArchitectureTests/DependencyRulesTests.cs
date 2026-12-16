using App.Domain.Common;

using FluentAssertions;

using NetArchTest.Rules;

namespace App.ArchitectureTests;

public sealed class DependencyRulesTests
{
    private static readonly string[] Features = ["Company", "Deals", "Home", "Members", "Plan", "SignIn", "Teams"];

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore")]
    [InlineData("Npgsql")]
    [InlineData("App.Infrastructure")]
    [InlineData("App.Api")]
    public void Domain_depends_on_nothing_but_the_base_library(string forbidden)
    {
        var result = Types.InAssembly(typeof(MonthKey).Assembly)
            .ShouldNot()
            .HaveDependencyOn(forbidden)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "App.Domain must stay pure; offending types: {0}",
            string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_the_api()
    {
        var result = Types.InAssembly(typeof(App.Infrastructure.Persistence.KeystoneDbContext).Assembly)
            .ShouldNot()
            .HaveDependencyOn("App.Api")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "offending types: {0}", string.Join(", ", result.FailingTypeNames ?? []));
    }

    [Theory]
    [InlineData("Company")]
    [InlineData("SignIn")]
    public void A_feature_folder_does_not_reach_into_another_feature(string feature)
    {
        var others = Features.Where(other => other != feature)
            .Select(other => $"App.Api.Features.{other}")
            .ToArray();

        var result = Types.InAssembly(typeof(Program).Assembly)
            .That()
            .ResideInNamespace($"App.Api.Features.{feature}")
            .ShouldNot()
            .HaveDependencyOnAny(others)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "feature {0} must use Platform or Domain instead; offending types: {1}",
            feature,
            string.Join(", ", result.FailingTypeNames ?? []));
    }
}