using App.Api.Platform.Permissions;
using App.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

/// <summary>
/// REQ-SETUP-003 Members and roster: routes and messages. Each action lives in its own file:
/// MemberEndpoints.Read (list, details, history), .Details (add, edit), .Roster (change, remove),
/// .WeeklyOff, and .Rules (checks the changes share).
/// </summary>
public static partial class MemberEndpoints
{
    public const string ViewDeniedMessage = "You don't have permission to see members.";
    public const string ManageDeniedMessage = "You don't have permission to manage members.";
    public const string OwnLineMessage = "Ask someone else to change your own pay or position.";
    public const string NotFoundMessage = "This member doesn't exist or isn't in your part of the company.";
    public const string NameMessage = "Enter the member's name.";
    public const string EmailMessage = "Enter a valid email address.";
    public const string ChangePastMonthMessage = "A change can't start in a past month.";
    public const string PayMessage = "Enter fixed pay of 0 or more, to the paisa.";
    public const string PodNeededMessage = "Choose a pod. Only a Senior Manager sits over the whole team without one.";
    public const string PodNotInTeamMessage = "Choose a pod in this team.";
    public const string TeamMessage = "Choose a team.";
    public const string FromMonthMessage = "Choose the month the change starts.";
    public const string PlaceDeniedMessage = "You can only place members in your own part of the company.";
    public const string DayNeededMessage = "Choose the member's weekly off day.";
    public const string PastMonthMessage = "A weekly off day change can't start in a past month.";
    public const string NotInPodMessage = "This member isn't in a pod.";

    public static void MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var members = app.MapGroup("/api/members");
        members.MapGet("/", ListAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        members.MapGet("/{memberId:guid}", GetAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        members.MapPost("/", AddAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPut("/{memberId:guid}", UpdateAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/roster", ChangeRosterAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/remove-from-pod", RemoveFromPodAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/remove", RemoveFromCompanyAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPut("/{memberId:guid}/weekly-off", ChangeWeeklyOffAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
    }

    public static string EmailTakenMessage(string email) => $"Someone in this company already uses {email}.";

    public static string AsmTakenMessage(string pod, string asm, MonthKey month) =>
        $"{pod} already has an ASM ({asm}) in {month.Label}.";

    public static string NoAsmWarning(string pod, MonthKey month) => $"{pod} has no ASM in {month.Label}.";

    public static string AddsNothingWarning(string name) =>
        $"{name} adds nothing to Pod Pay, so the pod's target won't include them.";

    public static string LeftCompanyMessage(string name) => $"{name} has been removed from the company.";
}