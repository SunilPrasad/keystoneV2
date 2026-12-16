using App.Domain.Security;

using FluentAssertions;

namespace App.Domain.Tests.Security;

public sealed class ScopeRulesTests
{
    private static readonly Guid TeamA = Guid.NewGuid();
    private static readonly Guid TeamB = Guid.NewGuid();
    private static readonly Guid Pod1 = Guid.NewGuid();
    private static readonly Guid Pod2 = Guid.NewGuid();
    private static readonly Placement Viewer = new(Guid.NewGuid(), TeamA, Pod1);

    [Theory, Trait("AC", "REQ-SETUP-003 AC-1")]
    [InlineData(PermissionScope.Own, false, false, false)]
    [InlineData(PermissionScope.Pod, true, false, false)]
    [InlineData(PermissionScope.Team, true, true, false)]
    [InlineData(PermissionScope.Company, true, true, true)]
    public void A_scope_covers_the_same_pod_team_or_company(PermissionScope scope, bool samePod, bool sameTeam, bool otherTeam)
    {
        ScopeRules.Covers(scope, Viewer, new Placement(Guid.NewGuid(), TeamA, Pod1)).Should().Be(samePod);
        ScopeRules.Covers(scope, Viewer, new Placement(Guid.NewGuid(), TeamA, Pod2)).Should().Be(sameTeam);
        ScopeRules.Covers(scope, Viewer, new Placement(Guid.NewGuid(), TeamB, null)).Should().Be(otherTeam);
        ScopeRules.Covers(scope, Viewer, Viewer).Should().BeTrue("every scope covers yourself");
    }
}