using App.Domain.Organisation;

namespace App.Api.Features.Teams;

/// <summary>The Teams screen (REQ-SETUP-002): every live team with its pods and weekly off day.</summary>
public sealed record TeamsResponse(string CurrentMonth, DayOfWeek? CompanyWeeklyOffDay, IReadOnlyList<TeamResponse> Teams);

/// <summary>
/// One team. <see cref="WeeklyOffChoice"/> is what the team follows this month and <see cref="WeeklyOffDay"/> the day
/// that gives (null = none).
/// </summary>
public sealed record TeamResponse(
    Guid Id,
    string Name,
    TeamWeeklyOffChoice WeeklyOffChoice,
    DayOfWeek? WeeklyOffDay,
    IReadOnlyList<TeamWeeklyOffChangeResponse> UpcomingWeeklyOffChanges,
    IReadOnlyList<PodResponse> Pods);

public sealed record TeamWeeklyOffChangeResponse(string FromMonth, TeamWeeklyOffChoice Choice, DayOfWeek? Day);

/// <summary>A pod and who is in it this month, by name (REQ-SETUP-003). Names and designations only, never pay.</summary>
public sealed record PodResponse(Guid Id, string Name, IReadOnlyList<PodMemberResponse> Members);

/// <summary>Designation is a label only (REQ-SETUP-008 AC-5); empty when the person has none.</summary>
public sealed record PodMemberResponse(Guid Id, string Name, string? Designation);

/// <summary>Add or rename a team or pod.</summary>
public sealed record NameRequest(string? Name);

/// <summary>A team's weekly off change. Day only with the Day choice; FromMonth is "yyyy-MM".</summary>
public sealed record TeamWeeklyOffRequest(TeamWeeklyOffChoice Choice, DayOfWeek? Day, string? FromMonth);