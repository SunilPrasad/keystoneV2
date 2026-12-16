using App.Domain.Plan;

namespace App.Api.Features.Plan;

/// <summary>
/// Plan › Pod targets for one team and month (REQ-PLAN-001). Months are "yyyy-MM". Pod Pay is null when the viewer
/// may not see pay; <see cref="Team"/> is null when the viewer sees only their own pod.
/// </summary>
public sealed record TargetsResponse(
    string CurrentMonth,
    string Month,
    bool Editable,
    IReadOnlyList<TargetTeamOption> Teams,
    Guid? TeamId,
    TeamTargetResponse? Team,
    TargetSettingsResponse? Settings,
    IReadOnlyList<PodTargetResponse> Pods);

public sealed record TargetTeamOption(Guid Id, string Name);

/// <summary>AC-4: the sum of the pods' targets used, or the team's own override.</summary>
public sealed record TeamTargetResponse(decimal Computed, decimal? Override, decimal Used, bool CanSet);

/// <summary>
/// The settings in force in the month (AC-6). FromMonth is null while the team uses the defaults. Upcoming lists
/// changes that start after the month.
/// </summary>
public sealed record TargetSettingsResponse(
    decimal TargetMultiple,
    decimal BuildingFrom,
    decimal ExcellentFrom,
    decimal PlanningNetPerDeal,
    string? FromMonth,
    bool CanChange,
    IReadOnlyList<TargetSettingsChangeResponse> Upcoming);

public sealed record TargetSettingsChangeResponse(
    string FromMonth, decimal TargetMultiple, decimal BuildingFrom, decimal ExcellentFrom, decimal PlanningNetPerDeal);

public sealed record PodTargetResponse(
    Guid PodId,
    string PodName,
    string? AsmName,
    decimal? PodPay,
    decimal Computed,
    decimal? Override,
    decimal Used,
    TargetZones Zones,
    bool CanSet,
    IReadOnlyList<string> Warnings);

/// <summary>Set an override for a month ("yyyy-MM"); a null amount clears it.</summary>
public sealed record TargetOverrideRequest(string? Month, decimal? Amount);

/// <summary>
/// Change a team's target settings from a month ("yyyy-MM") on. A missing planning net per deal keeps the one in
/// force (REQ-HOME-001 AC-5).
/// </summary>
public sealed record TargetSettingsRequest(
    string? FromMonth, decimal TargetMultiple, decimal BuildingFrom, decimal ExcellentFrom, decimal? PlanningNetPerDeal = null);