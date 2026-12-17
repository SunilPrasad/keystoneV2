using App.Api.Platform.Permissions;
using App.Domain.Deals;

namespace App.Api.Features.Deals;

/// <summary>
/// REQ-DEAL-001 Log a deal: routes and messages. Reading lives in DealEndpoints.Read, logging, changing and removing in
/// DealEndpoints.Changes. Deals are logged for this month only; a past month's deals are fixed.
/// </summary>
public static partial class DealEndpoints
{
    public const string DeniedMessage = "You don't have permission to see deals.";
    public const string TeamNotFoundMessage = "This team doesn't exist or isn't in your part of the company.";
    public const string DealNotFoundMessage = "This deal doesn't exist or isn't in your part of the company.";
    public const string MonthMessage = "Choose a month.";
    public const string DateMessage = "A deal can only be logged for this month, up to today.";
    public const string PastMonthMessage = "A deal from a past month can't be changed.";
    public const string PropertyMessage = "Enter the property, in up to 200 characters.";
    public const string RenterMessage = "Keep the renter's name to 200 characters.";
    public const string TypeMessage = "Choose the type of deal.";
    public const string GrossMessage = "Enter the gross brokerage: ₹0 or more, to the paisa. A Service deal has no brokerage.";
    public const string ShareMessage = "Enter the share as 0 to 100%, to two decimals.";
    public const string ClosedByMessage = "Choose whose deal this is: someone in a pod this month who can close deals.";
    public const string CoordinatorMessage = "Choose a Sales Coordinator in the same team, or leave it empty.";
    public const string ScopeMessage = "You can only log deals for your own part of the company.";
    public const string LogDeniedMessage = "You don't have permission to log deals.";
    public const string ChangeDeniedMessage = "You don't have permission to change deals.";
    public const string ChangeScopeMessage = "You can only change deals in your own part of the company.";

    public static IEndpointRouteBuilder MapDealEndpoints(this IEndpointRouteBuilder app)
    {
        var deals = app.MapGroup("/api/deals");
        deals.MapGet("/", GetAsync).RequirePermission(PermissionCodes.DealsView, DeniedMessage);
        deals.MapPost("/", LogAsync).RequirePermission(PermissionCodes.DealsClose, LogDeniedMessage);
        deals.MapPut("/{dealId:guid}", ChangeAsync).RequirePermission(PermissionCodes.DealsEdit, ChangeDeniedMessage);
        deals.MapDelete("/{dealId:guid}", RemoveAsync).RequirePermission(PermissionCodes.DealsEdit, ChangeDeniedMessage);
        return app;
    }

    private static readonly IReadOnlyList<DealTypeOption> Types =
        [.. Enum.GetValues<DealType>().Select(type => new DealTypeOption(type, DealRules.Label(type), DealRules.DefaultSharePercent(type)))];
}