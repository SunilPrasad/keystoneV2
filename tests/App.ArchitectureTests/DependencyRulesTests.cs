using App.Domain.Common;

using FluentAssertions;

using NetArchTest.Rules;

namespace App.ArchitectureTests;

public sealed class DependencyRulesTests
{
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
}