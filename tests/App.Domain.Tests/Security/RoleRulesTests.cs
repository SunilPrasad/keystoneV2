using App.Domain.Security;

using FluentAssertions;

namespace App.Domain.Tests.Security;

public sealed class RoleRulesTests
{
    [Theory, Trait("AC", "REQ-SETUP-004 AC-3")]
    [InlineData(false, PermissionScope.Pod, PermissionScope.Pod)]
    [InlineData(false, PermissionScope.Own, PermissionScope.Own)]
    [InlineData(true, PermissionScope.Own, PermissionScope.Company)]
    [InlineData(true, PermissionScope.Team, PermissionScope.Company)]
    public void A_company_wide_permission_is_always_given_at_company_scope(bool isCompanyOnly, PermissionScope requested, PermissionScope expected) =>
        RoleRules.ScopeFor(isCompanyOnly, requested).Should().Be(expected);

    [Theory, Trait("AC", "REQ-SETUP-004 AC-4")]
    [InlineData(new[] { PermissionScope.Pod, PermissionScope.Team }, PermissionScope.Team)]
    [InlineData(new[] { PermissionScope.Own }, PermissionScope.Own)]
    [InlineData(new[] { PermissionScope.Company, PermissionScope.Own }, PermissionScope.Company)]
    public void The_wider_scope_wins_when_two_roles_give_the_same_permission(PermissionScope[] scopes, PermissionScope expected) =>
        RoleRules.Widest(scopes).Should().Be(expected);

    [Theory, Trait("AC", "REQ-SETUP-004 AC-5")]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, false)]
    [InlineData(false, 1, false)]
    public void The_admin_role_keeps_at_least_one_person(bool isAdminRole, int peopleInRole, bool leavesEmpty) =>
        RoleRules.LeavesAdminRoleEmpty(isAdminRole, peopleInRole).Should().Be(leavesEmpty);

    [Fact, Trait("AC", "REQ-SETUP-004 AC-6")]
    public void Changing_your_own_roles_is_an_own_change()
    {
        var me = Guid.NewGuid();

        RoleRules.IsOwnChange(me, me).Should().BeTrue();
        RoleRules.IsOwnChange(me, Guid.NewGuid()).Should().BeFalse();
    }
}