using App.Domain.Organisation;

namespace App.Api.Features.Members;

/// <summary>
/// Team setup › Members (REQ-SETUP-003). Fixed pay and Pod Pay are null wherever the viewer may not see pay (AC-1).
/// </summary>
public sealed record MembersResponse(
    string CurrentMonth,
    bool CanAdd,
    IReadOnlyList<MemberRow> Members,
    IReadOnlyList<PodSummary> Pods,
    IReadOnlyList<TeamOption> Teams,
    IReadOnlyList<DesignationOption> Designations,
    bool CanManageLogins);

/// <summary>A member with where they sit this month (empty when they have no roster line now).</summary>
public sealed record MemberRow(
    Guid Id,
    string Name,
    string Email,
    DateOnly JoinedDate,
    DateOnly? LeftDate,
    Guid? DesignationId,
    string? Designation,
    Guid? TeamId,
    string? TeamName,
    Guid? PodId,
    string? PodName,
    decimal? FixedPay,
    bool? InPodPay,
    DayOfWeek? WeeklyOffDay,
    bool IsMe,
    bool CanManage,
    MemberSignIn SignIn);

/// <summary>REQ-SETUP-005: the Active switch, invitation status (AC-1) and last sign-in (AC-11).</summary>
public sealed record MemberSignIn(
    bool IsActive, LoginStatus Status, DateTimeOffset? LastSignInAt, DateTimeOffset? InvitationExpiresAt);

/// <summary>A pod this month: its Pod Pay (null when hidden) and warnings (AC-8).</summary>
public sealed record PodSummary(
    Guid TeamId, string TeamName, Guid PodId, string PodName, decimal? PodPay, IReadOnlyList<string> Warnings);

/// <summary>For the team and pod pickers.</summary>
public sealed record TeamOption(Guid Id, string Name, IReadOnlyList<PodOption> Pods);

public sealed record PodOption(Guid Id, string Name);

/// <summary>REQ-SETUP-008: for the designation picker on the member form.</summary>
public sealed record DesignationOption(Guid Id, string Name);

public sealed record MemberDetail(
    Guid Id,
    string Name,
    string Email,
    DateOnly JoinedDate,
    DateOnly? LeftDate,
    Guid? DesignationId,
    string? Designation,
    string CurrentMonth,
    bool IsMe,
    bool CanManage,
    bool CanViewPay,
    MemberWeeklyOffChoice WeeklyOffChoice,
    DayOfWeek? WeeklyOffDay,
    IReadOnlyList<MemberWeeklyOffChangeResponse> UpcomingWeeklyOffChanges,
    IReadOnlyList<RosterLineResponse> History,
    IReadOnlyList<MemberChange> Changes,
    IReadOnlyList<string> Warnings,
    MemberSignIn SignIn,
    bool CanManageLogins);

/// <summary>What kind of change a history entry records (REQ-SETUP-003b).</summary>
public enum MemberChangeKind
{
    Added,
    RosterChanged,
    DetailsEdited,
    WeeklyOffChanged,
    RemovedFromPod,
    RemovedFromCompany,
}

/// <summary>
/// One entry in a member's change history, newest first. Items are what changed; values are plain data
/// ("2026-11", "45000.00", "Pod A", "Sales Executive", "true", "Sunday", "TeamDefault") for the screen to word and format.
/// </summary>
public sealed record MemberChange(
    MemberChangeKind Kind, string? FromMonth, DateTimeOffset ChangedAt, string? ChangedBy, IReadOnlyList<MemberChangeItem> Items);

/// <summary>Field is one of: joined, team, pod, pay, inPodPay, name, email, designation, weeklyOff, leftDate.</summary>
public sealed record MemberChangeItem(string Field, string? Before, string? After);

public sealed record MemberWeeklyOffChangeResponse(string FromMonth, MemberWeeklyOffChoice Choice, DayOfWeek? Day);

/// <summary>One roster line; months are "yyyy-MM", UntilMonth null means onwards.</summary>
public sealed record RosterLineResponse(
    Guid Id,
    string FromMonth,
    string? UntilMonth,
    Guid TeamId,
    string TeamName,
    Guid? PodId,
    string? PodName,
    decimal? FixedPay,
    bool InPodPay);

/// <summary>
/// Where a member sits from a month, and on what pay. The pod is optional; InPodPay counts only with a pod
/// (REQ-SETUP-008 AC-6).
/// </summary>
public sealed record RosterLineRequest(Guid TeamId, Guid? PodId, decimal FixedPay, bool InPodPay);

/// <summary>
/// Add a member to the company this month. FirstLine is empty for someone outside sales; StartMonth ("yyyy-MM", this
/// month or later, default this month) is when the pod place starts.
/// </summary>
public sealed record AddMemberRequest(
    string? Name, string? Email, RosterLineRequest? FirstLine, string? StartMonth, Guid? DesignationId = null);

/// <summary>Replaces name, email and designation; an empty DesignationId leaves the member without one.</summary>
public sealed record UpdateMemberRequest(string? Name, string? Email, Guid? DesignationId = null);

/// <summary>A pay rise, promotion or pod move from a month ("yyyy-MM") on (AC-4).</summary>
public sealed record RosterChangeRequest(string? FromMonth, RosterLineRequest Line);

public sealed record MemberWeeklyOffRequest(MemberWeeklyOffChoice Choice, DayOfWeek? Day, string? FromMonth);