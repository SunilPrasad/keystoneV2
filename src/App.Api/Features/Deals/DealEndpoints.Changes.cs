using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Domain.Common;
using App.Domain.Deals;
using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Deals;

// REQ-DEAL-001: log, change and remove a deal, this month only.
public static partial class DealEndpoints
{
    private static async Task<IResult> LogAsync(DealRequest request, DealRequestContext context, CancellationToken cancellationToken)
    {
        var (details, problem) = await CheckAsync(request, context, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var deal = new Deal { Id = Guid.NewGuid() };
        details!.ApplyTo(deal);
        context.Database.Deals.Add(deal);
        context.Audit.Add("deal.logged", "deal", deal.Id, null, Snapshot(deal));
        await context.Database.SaveChangesAsync(cancellationToken);
        return Results.Created($"/api/deals/{deal.Id}", await ReadAsync(context, deal.TeamId, MonthKey.From(deal.DealDate), cancellationToken));
    }

    private static async Task<IResult> ChangeAsync(Guid dealId, DealRequest request, DealRequestContext context, CancellationToken cancellationToken)
    {
        var (deal, found) = await FindChangeableAsync(dealId, context, cancellationToken);
        if (deal is null)
        {
            return found!;
        }

        var (details, problem) = await CheckAsync(request, context, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        var before = Snapshot(deal);
        details!.ApplyTo(deal);
        context.Audit.Add("deal.changed", "deal", deal.Id, before, Snapshot(deal));
        await context.Database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, deal.TeamId, MonthKey.From(deal.DealDate), cancellationToken));
    }

    /// <summary>AC-6: the deal leaves every total; it is removed softly and the audit log keeps it.</summary>
    private static async Task<IResult> RemoveAsync(Guid dealId, DealRequestContext context, CancellationToken cancellationToken)
    {
        var (deal, found) = await FindChangeableAsync(dealId, context, cancellationToken);
        if (deal is null)
        {
            return found!;
        }

        context.Audit.Add("deal.removed", "deal", deal.Id, Snapshot(deal), null);
        context.Database.Deals.Remove(deal);
        await context.Database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, deal.TeamId, MonthKey.From(deal.DealDate), cancellationToken));
    }

    /// <summary>
    /// A deal the viewer may change: one they can see (else 404), within their "Edit and delete deals" scope (else 403,
    /// REQ-SETUP-004 AC-9), from this month (REQ-DEAL-001 AC-4).
    /// </summary>
    private static async Task<(Deal? Deal, IResult? Problem)> FindChangeableAsync(Guid dealId, DealRequestContext context, CancellationToken cancellationToken)
    {
        var deal = await context.Database.Deals.SingleOrDefaultAsync(row => row.Id == dealId, cancellationToken);
        var access = await context.AccessAsync(cancellationToken);
        if (deal is null || !access.CanSee(deal.ClosedByMemberId, deal.TeamId, deal.PodId))
        {
            return (null, ProblemResponses.NotFound(DealNotFoundMessage));
        }

        if (!access.CanChange(deal.ClosedByMemberId, deal.TeamId, deal.PodId))
        {
            return (null, ProblemResponses.Forbidden(ChangeScopeMessage));
        }

        var calendar = await context.CalendarAsync(cancellationToken);
        return MonthKey.From(deal.DealDate) == calendar.CurrentMonth
            ? (deal, null)
            : (null, ProblemResponses.Validation("dealDate", PastMonthMessage));
    }

    /// <summary>Checks a deal against AC-1 to AC-4 and works out its pod and net brokerage.</summary>
    private static async Task<(DealDetails? Details, IResult? Problem)> CheckAsync(
        DealRequest request, DealRequestContext context, CancellationToken cancellationToken)
    {
        var calendar = await context.CalendarAsync(cancellationToken);
        if (request.DealDate is not { } dealDate || !DealRules.IsValidDealDate(dealDate, calendar.Today))
        {
            return (null, ProblemResponses.Validation("dealDate", DateMessage));
        }

        if (DealRules.NormaliseText(request.Property) is not { } property)
        {
            return (null, ProblemResponses.Validation("property", PropertyMessage));
        }

        var renter = DealRules.NormaliseText(request.Renter);
        if (renter is null && !string.IsNullOrWhiteSpace(request.Renter))
        {
            return (null, ProblemResponses.Validation("renter", RenterMessage));
        }

        if (request.Type is not { } type || !Enum.IsDefined(type))
        {
            return (null, ProblemResponses.Validation("type", TypeMessage));
        }

        var gross = request.Gross ?? -1m;
        if (!DealRules.IsValidGross(type, gross))
        {
            return (null, ProblemResponses.Validation("gross", GrossMessage));
        }

        var share = request.SharePercent ?? DealRules.DefaultSharePercent(type);
        if (!DealRules.IsValidSharePercent(share))
        {
            return (null, ProblemResponses.Validation("sharePercent", ShareMessage));
        }

        // AC-1, AC-2: the deal counts toward the pod whose deal it is, this month. REQ-SETUP-004 AC-10: whose deal is
        // someone with "Close deals" from one of their roles.
        var firstDay = calendar.CurrentMonth.FirstDay;
        var closer = request.ClosedByMemberId is { } closedBy
            ? await context.Database.Roster.AsNoTracking()
                .Where(line => line.MemberId == closedBy && line.PodId != null
                    && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
                .Select(line => new { line.MemberId, line.TeamId, PodId = line.PodId!.Value })
                .FirstOrDefaultAsync(cancellationToken)
            : null;
        if (closer is null
            || !(await PermissionHolders.MemberIdsAsync(context.Database, PermissionCodes.DealsClose, cancellationToken)).Contains(closer.MemberId))
        {
            return (null, ProblemResponses.Validation("closedByMemberId", ClosedByMessage));
        }

        var access = await context.AccessAsync(cancellationToken);
        if (!access.CanLogFor(closer.MemberId, closer.TeamId, closer.PodId))
        {
            return (null, ProblemResponses.Forbidden(ScopeMessage));
        }

        if (request.CoordinatorMemberId is { } coordinator
            && !await context.Database.Roster.AsNoTracking().AnyAsync(
                line => line.MemberId == coordinator && line.TeamId == closer.TeamId && line.Position == Position.SalesCoordinator
                    && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay),
                cancellationToken))
        {
            return (null, ProblemResponses.Validation("coordinatorMemberId", CoordinatorMessage));
        }

        return (new DealDetails(
            dealDate, property, renter, type, gross, share, DealRules.Net(gross, share), closer.MemberId, closer.TeamId, closer.PodId, request.CoordinatorMemberId), null);
    }

    private static object Snapshot(Deal deal) => new
    {
        deal.DealDate,
        deal.Property,
        deal.Renter,
        Type = deal.Type.ToString(),
        deal.Gross,
        deal.SharePercent,
        deal.Net,
        deal.ClosedByMemberId,
        deal.PodId,
        deal.CoordinatorMemberId,
    };

    /// <summary>A deal's details once checked.</summary>
    private sealed record DealDetails(
        DateOnly DealDate,
        string Property,
        string? Renter,
        DealType Type,
        decimal Gross,
        decimal SharePercent,
        decimal Net,
        Guid ClosedByMemberId,
        Guid TeamId,
        Guid PodId,
        Guid? CoordinatorMemberId)
    {
        public void ApplyTo(Deal deal)
        {
            deal.DealDate = DealDate;
            deal.Property = Property;
            deal.Renter = Renter;
            deal.Type = Type;
            deal.Gross = Gross;
            deal.SharePercent = SharePercent;
            deal.Net = Net;
            deal.ClosedByMemberId = ClosedByMemberId;
            deal.TeamId = TeamId;
            deal.PodId = PodId;
            deal.CoordinatorMemberId = CoordinatorMemberId;
        }
    }
}