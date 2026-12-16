namespace App.Api.Platform.Permissions;

/// <summary>The permission codes the API checks; they match the rows in the permissions table.</summary>
public static class PermissionCodes
{
    public const string MembersView = "members.view";
    public const string MembersManage = "members.manage";
    public const string OrganisationManage = "organisation.manage";
    public const string SalariesView = "salaries.view";
    public const string SecurityGroupsManage = "security_groups.manage";
    public const string InvitationsManage = "invitations.manage";
    public const string AuditLogView = "audit_log.view";
    public const string SettingsManage = "settings.manage";
    public const string TargetsSet = "targets.set";
}