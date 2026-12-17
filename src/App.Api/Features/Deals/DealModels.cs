using App.Domain.Deals;

namespace App.Api.Features.Deals;

/// <summary>
/// The Deals page for one team and month (REQ-DEAL-001). Months are "yyyy-MM", dates "yyyy-MM-dd", money in rupees.
/// Only the pods the viewer may see are included, and the totals add up those pods' deals.
/// </summary>
public sealed record DealsResponse(
    string CurrentMonth,
    string Month,
    bool Editable,
    IReadOnlyList<DealTeamOption> Teams,
    Guid? TeamId,
    DealTotalsResponse Totals,
    IReadOnlyList<PodDealsResponse> Pods,
    IReadOnlyList<DealResponse> Deals,
    DealFormOptions? Form);

public sealed record DealTeamOption(Guid Id, string Name);

/// <summary>AC-5 tiles. AverageNet is null when there are no deals.</summary>
public sealed record DealTotalsResponse(decimal NetBrokerage, int DealsRented, decimal? AverageNet);

/// <summary>AC-5: a pod's net brokerage next to its pod target for the month.</summary>
public sealed record PodDealsResponse(Guid PodId, string PodName, decimal NetBrokerage, int DealsRented, decimal Target);

public sealed record DealResponse(
    Guid Id,
    DateOnly DealDate,
    string Property,
    string? Renter,
    DealType Type,
    string TypeLabel,
    decimal Gross,
    decimal SharePercent,
    decimal Net,
    Guid ClosedByMemberId,
    string ClosedByName,
    Guid PodId,
    string PodName,
    Guid? CoordinatorMemberId,
    string? CoordinatorName,
    bool CanChange);

/// <summary>What the log-deal form offers; null when the month is not this month or the viewer can't log deals.</summary>
public sealed record DealFormOptions(
    string FirstDay,
    string Today,
    IReadOnlyList<DealTypeOption> Types,
    IReadOnlyList<DealPersonOption> Closers,
    IReadOnlyList<DealPersonOption> Coordinators);

public sealed record DealTypeOption(DealType Type, string Label, decimal DefaultSharePercent);

/// <summary>A person to pick; PodName is their pod this month, if any, and Designation their label (REQ-SETUP-008 AC-5).</summary>
public sealed record DealPersonOption(Guid MemberId, string Name, string? PodName, string? Designation);

/// <summary>
/// Log or change a deal. The pod comes from whose deal it is; net brokerage is worked out from gross and share.
/// A missing share uses the type's default.
/// </summary>
public sealed record DealRequest(
    DateOnly? DealDate,
    string? Property,
    string? Renter,
    DealType? Type,
    decimal? Gross,
    decimal? SharePercent,
    Guid? ClosedByMemberId,
    Guid? CoordinatorMemberId);