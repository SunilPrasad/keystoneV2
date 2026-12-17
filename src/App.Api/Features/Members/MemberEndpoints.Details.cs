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

        if (await context.EmailUsedElsewhereAsync(email, cancellationToken))
        {
            return ProblemResponses.Conflict(Invitations.InvitationEndpoints.EmailElsewhereMessage);
        }

        var (designation, designationProblem) = await DesignationAsync(database, request.DesignationId, cancellationToken);
        if (designationProblem is not null)
        {
            return designationProblem;
        }

        var member = new Member
        {
            Id = Guid.NewGuid(),
            Name = MemberRules.NormaliseName(request.Name)!,
            Email = email,
            JoinedDate = month.FirstDay,
            DesignationId = request.DesignationId,
        };
        database.Members.Add(member);
        RosterLine? line = null;
        if (request.FirstLine is { } first)
        {
            if (await LineProblemAsync(database, first, cancellationToken) is { } lineProblem)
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
            member.DesignationId,
            Designation = designation,
            FirstLine = line is null ? null : Snapshot(line),
        });
        return await SaveAsync(context, member, StatusCodes.Status201Created, EmailTakenMessage(email), cancellationToken);
    }

    /// <summary>Changes name, email and designation. REQ-SETUP-008 AC-3: the designation has no history.</summary>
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
        if (name == member!.Name && email == member.Email && request.DesignationId == member.DesignationId)
        {
            return Results.Ok(await ReadDetailAsync(context, member, cancellationToken));
        }

        if (await EmailTakenAsync(context.Database, email, member.Id, cancellationToken))
        {
            return ProblemResponses.Conflict(EmailTakenMessage(email));
        }

        if (email != member.Email)
        {
            // REQ-SETUP-005: the email someone signs in with is fixed once they have joined (AC-4).
            if ((await context.LoginsAsync(cancellationToken)).GetValueOrDefault(member.Id)?.Status == LoginStatus.Joined)
            {
                return ProblemResponses.Conflict(JoinedEmailMessage(member.Name));
            }

            if (await context.EmailUsedElsewhereAsync(email, cancellationToken))
            {
                return ProblemResponses.Conflict(Invitations.InvitationEndpoints.EmailElsewhereMessage);
            }

            // A link sent to the old address stops working.
            await context.CancelInvitationsAsync(member.Id, cancellationToken);
        }

        var (designation, designationProblem) = await DesignationAsync(context.Database, request.DesignationId, cancellationToken);
        if (designationProblem is not null)
        {
            return designationProblem;
        }

        // REQ-SETUP-008 AC-8: a change of designation is in the audit log with the rest, by id and by name.
        var (oldDesignation, _) = await DesignationAsync(context.Database, member.DesignationId, cancellationToken);
        context.Audit.Add(
            "member.updated",
            "member",
            member.Id,
            new { member.Name, member.Email, member.DesignationId, Designation = oldDesignation },
            new { Name = name, Email = email, request.DesignationId, Designation = designation });
        member.Name = name;
        member.Email = email;
        member.DesignationId = request.DesignationId;
        return await SaveAsync(context, member, StatusCodes.Status200OK, EmailTakenMessage(email), cancellationToken);
    }
}