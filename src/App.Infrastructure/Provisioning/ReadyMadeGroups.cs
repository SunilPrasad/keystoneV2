using App.Domain.Security;

namespace App.Infrastructure.Provisioning;

/// <summary>
/// The security groups every new company starts with (REQ-SETUP-004). Companies may change all of them except Admin,
/// which always holds every permission at Company scope. Later features add their own permissions here.
/// </summary>
public static class ReadyMadeGroups
{
    public const string Admin = "Admin";

    public static IReadOnlyList<(string Name, IReadOnlyList<(string Code, PermissionScope Scope)> Permissions)> Editable { get; } =
    [
        ("Senior Manager", [("members.view", PermissionScope.Team), ("salaries.view", PermissionScope.Team), ("targets.set", PermissionScope.Team)]),
        ("ASM", [("members.view", PermissionScope.Pod)]),
        ("SE", [("members.view", PermissionScope.Own)]),
        ("SC", [("members.view", PermissionScope.Pod)]),
    ];
}