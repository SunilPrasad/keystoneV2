namespace App.Api.Platform.Permissions;

/// <summary>The permission codes the API checks; they match the rows in the permissions table.</summary>
public static class PermissionCodes
{
    public const string HomeView = "home.view";
    public const string DealsView = "deals.view";
    public const string DealsClose = "deals.close";
    public const string DealsEdit = "deals.edit";
    public const string MembersView = "members.view";
    public const string MembersManage = "members.manage";
    public const string SalariesView = "salaries.view";
    public const string TargetsView = "targets.view";
    public const string TargetsSet = "targets.set";
    public const string OrganisationManage = "organisation.manage";
    public const string InvitationsManage = "invitations.manage";
    public const string SettingsManage = "settings.manage";
    public const string AuditLogView = "audit_log.view";
    public const string RolesManage = "roles.manage";

    /// <summary>REQ-SETUP-008: Admin-only, never offered to other roles.</summary>
    public const string DesignationsManage = "designations.manage";
}