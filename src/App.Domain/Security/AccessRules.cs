namespace App.Domain.Security;

/// <summary>REQ-SETUP-005 AC-7: the Active switch.</summary>
public static class AccessRules
{
    /// <summary>True when making this member inactive would leave the company with no active Admin.</summary>
    public static bool LeavesNoActiveAdmin(IReadOnlyCollection<Guid> activeAdmins, Guid memberId) =>
        activeAdmins.Contains(memberId) && activeAdmins.Count == 1;
}