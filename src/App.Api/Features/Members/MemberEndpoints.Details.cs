using App.Api.Platform.Errors;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

// REQ-SETUP-003: add a member, and change their name or email.
public static partial class MemberEndpoints
{
    private static async Task<IResult> AddAsync(AddMemberRequest request, MemberRequest context, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        if (MemberProblem(request.Name, request.Email) is { } invalid)
        {
            return invalid;
        }

        // Members join this month; a pod place may start this month or later (no past months).
        var month = await context.MonthAsync(cancellationToken);
        var start = month;
        if (request.FirstLine is not null && request.StartMonth is { } startText)
        {
            if (!MonthKey.TryParse(startText, out start))
            {
                return ProblemResponses.Validation("startMonth", FromMonthMessage);
            }

            if (start < month)
            {
                return ProblemResponses.Validation("startMonth", ChangePastMonthMessage);
            }
        }

        if (request.FirstLine is null ? !access.CanAddAnywhere : !access.CanPlace(request.FirstLine.TeamId, request.FirstLine.PodId))
        {
            return ProblemResponses.Forbidden(PlaceDeniedMessage);
        }

        var email = MemberRules.NormaliseEmail(request.Email)!;
        if (await EmailTakenAsync(database, email, null, cancellationToken))
        {
            return ProblemResponses.Conflict(EmailTakenMessage(email));
        }

        var member = new Member
        {
            Id = Guid.NewGuid(),
            Name = MemberRules.NormaliseName(request.Name)!,
            Email = email,
            JoinedDate = month.FirstDay,
        };
        database.Members.Add(member);
        RosterLine? line = null;
        if (request.FirstLine is { } first)
        {
            if (await LineProblemAsync(database, member.Id, first, start, null, cancellationToken) is { } lineProblem)
            {
                return lineProblem;
            }

            line = NewLine(member.Id, first, start, null);
            database.Roster.Add(line);
        }

        context.Audit.Add("member.created", "member", member.Id, null, new
        {
            member.Name,
            member.Email,
            member.JoinedDate,
            FirstLine = line is null ? null : Snapshot(line),
        });
        return await SaveAsync(context, member, StatusCodes.Status201Created, EmailTakenMessage(email), cancellationToken);
    }

    private static async Task<IResult> UpdateAsync(Guid memberId, UpdateMemberRequest request, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (MemberProblem(request.Name, request.Email) is { } invalid)
        {
            return invalid;
        }

        var name = MemberRules.NormaliseName(request.Name)!;
        var email = MemberRules.NormaliseEmail(request.Email)!;
        if (name == member!.Name && email == member.Email)
        {
            return Results.Ok(await ReadDetailAsync(context, member, cancellationToken));
        }

        if (await EmailTakenAsync(context.Database, email, member.Id, cancellationToken))
        {
            return ProblemResponses.Conflict(EmailTakenMessage(email));
        }

        context.Audit.Add("member.updated", "member", member.Id, new { member.Name, member.Email }, new { Name = name, Email = email });
        member.Name = name;
        member.Email = email;
        return await SaveAsync(context, member, StatusCodes.Status200OK, EmailTakenMessage(email), cancellationToken);
    }
}