using App.Api.Platform.Errors;
using App.Domain.Common;
using App.Domain.Organisation;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

// REQ-SETUP-003: change a member's roster line, or remove them from their pod or the company.
public static partial class MemberEndpoints
{
    private static async Task<IResult> ChangeRosterAsync(Guid memberId, RosterChangeRequest request, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken, ownChangeRefused: true);
        if (problem is not null)
        {
            return problem;
        }

        if (!MonthKey.TryParse(request.FromMonth, out var from))
        {
            return ProblemResponses.Validation("fromMonth", FromMonthMessage);
        }

        if (from < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("fromMonth", ChangePastMonthMessage);
        }

        if (member!.LeftDate is not null)
        {
            return ProblemResponses.Validation("fromMonth", LeftCompanyMessage(member.Name));
        }

        var access = await context.AccessAsync(cancellationToken);
        if (!access.CanPlace(request.Line.TeamId, request.Line.PodId))
        {
            return ProblemResponses.Forbidden(PlaceDeniedMessage);
        }

        var database = context.Database;
        if (await LineProblemAsync(database, member.Id, request.Line, from, null, cancellationToken) is { } lineProblem)
        {
            return lineProblem;
        }

        var lines = await database.Roster.Where(line => line.MemberId == member.Id).ToListAsync(cancellationToken);
        var before = lines.OrderBy(line => line.FromMonth).Select(Snapshot).ToList();
        Apply(database, lines, RosterPlan.ChangeFrom(from, lines.Select(Period)));
        var added = NewLine(member.Id, request.Line, from, null);
        database.Roster.Add(added);

        context.Audit.Add("roster.changed", "member", member.Id, new { member.Name, Lines = before }, new { member.Name, FromMonth = from.ToString(), Line = Snapshot(added) });
        return await SaveAsync(context, member, StatusCodes.Status200OK, null, cancellationToken);
    }

    /// <summary>
    /// The member stays in the company but leaves their pod. Nobody leaves mid-month: the current month still counts
    /// them, and they are out from next month (any planned change is dropped).
    /// </summary>
    private static async Task<IResult> RemoveFromPodAsync(Guid memberId, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken, ownChangeRefused: true);
        if (problem is not null)
        {
            return problem;
        }

        var database = context.Database;
        var month = await context.MonthAsync(cancellationToken);
        var lines = await database.Roster.Where(line => line.MemberId == member!.Id).ToListAsync(cancellationToken);
        var plan = RosterPlan.Leave(month, lines.Select(Period));
        if (plan.End.Count == 0 && plan.Drop.Count == 0)
        {
            return ProblemResponses.Validation("memberId", NotInPodMessage);
        }

        context.Audit.Add(
            "member.removed_from_pod",
            "member",
            member!.Id,
            new { member.Name, Lines = lines.OrderBy(line => line.FromMonth).Select(Snapshot).ToList() },
            new { member.Name, LastMonth = month.ToString() });
        Apply(database, lines, plan);
        return await SaveAsync(context, member, StatusCodes.Status200OK, null, cancellationToken);
    }

    /// <summary>The member leaves the company at the end of this month: this month still counts them.</summary>
    private static async Task<IResult> RemoveFromCompanyAsync(Guid memberId, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken, ownChangeRefused: true);
        if (problem is not null)
        {
            return problem;
        }

        if (member!.LeftDate is not null)
        {
            return ProblemResponses.Validation("memberId", LeftCompanyMessage(member.Name));
        }

        var database = context.Database;
        var month = await context.MonthAsync(cancellationToken);
        var lines = await database.Roster.Where(line => line.MemberId == member.Id).ToListAsync(cancellationToken);
        context.Audit.Add(
            "member.removed",
            "member",
            member.Id,
            new { member.Name, Lines = lines.OrderBy(line => line.FromMonth).Select(Snapshot).ToList() },
            new { member.Name, LeftDate = month.LastDay });
        Apply(database, lines, RosterPlan.Leave(month, lines.Select(Period)));
        member.LeftDate = month.LastDay;
        return await SaveAsync(context, member, StatusCodes.Status200OK, null, cancellationToken);
    }
}