namespace App.Domain.Security;

/// <summary>The rules for giving roles their permissions and people (REQ-SETUP-004).</summary>
public static class RoleRules
{
    /// <summary>AC-3: a company-wide action is always given at Company scope, whatever was asked for.</summary>
    public static PermissionScope ScopeFor(bool isCompanyOnly, PermissionScope requested) =>
        isCompanyOnly ? PermissionScope.Company : requested;

    /// <summary>AC-4: someone with several roles has the wider scope when two roles give the same permission.</summary>
    public static PermissionScope Widest(IEnumerable<PermissionScope> scopes) => scopes.Max();

    /// <summary>AC-5: the Admin role must keep at least one person.</summary>
    public static bool LeavesAdminRoleEmpty(bool isAdminRole, int peopleInRole) => isAdminRole && peopleInRole <= 1;

    /// <summary>AC-6: nobody changes their own roles.</summary>
    public static bool IsOwnChange(Guid actingMemberId, Guid memberId) => actingMemberId == memberId;
}