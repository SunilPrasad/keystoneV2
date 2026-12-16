using App.Api.Platform.Errors;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

// REQ-SETUP-003: change a member's weekly off day.
public static partial class MemberEndpoints
{
    private static async Task<IResult> ChangeWeeklyOffAsync(Guid memberId, MemberWeeklyOffRequest request, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken, ownChangeRefused: true);
        if (problem is not null)
        {
            return problem;
        }

        if (request.Choice == MemberWeeklyOffChoice.Day && request.Day is null)
        {
            return ProblemResponses.Validation("day", DayNeededMessage);
        }

        if (!MonthKey.TryParse(request.FromMonth, out var from))
        {
            return ProblemResponses.Validation("fromMonth", FromMonthMessage);
        }

        var database = context.Database;
        var wanted = new MemberWeeklyOffChange(from, request.Choice, request.Choice == MemberWeeklyOffChoice.Day ? request.Day : null);
        var rows = await database.MemberWeeklyOff.Where(row => row.MemberId == member!.Id).ToListAsync(cancellationToken);
        var before = MemberWeeklyOffSchedule.ChangeFor(from, rows.Select(row => new MemberWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek)))
            ?? new MemberWeeklyOffChange(from, MemberWeeklyOffChoice.TeamDefault, null);
        if (before.Choice == wanted.Choice && before.Day == wanted.Day)
        {
            return Results.Ok(await ReadDetailAsync(context, member!, cancellationToken));
        }

        if (from < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("fromMonth", PastMonthMessage);
        }

        var existing = rows.SingleOrDefault(row => row.FromMonth == from.FirstDay);
        if (existing is null)
        {
            database.MemberWeeklyOff.Add(new MemberWeeklyOff { MemberId = member!.Id, FromMonth = from.FirstDay, Choice = wanted.Choice, DayOfWeek = wanted.Day });
        }
        else
        {
            existing.Choice = wanted.Choice;
            existing.DayOfWeek = wanted.Day;
        }

        context.Audit.Add(
            "member.weekly_off_changed",
            "member",
            member!.Id,
            new { member.Name, Choice = before.Choice.ToString(), Day = before.Day?.ToString(), FromMonth = from.ToString() },
            new { member.Name, Choice = wanted.Choice.ToString(), Day = wanted.Day?.ToString(), FromMonth = from.ToString() });
        return await SaveAsync(context, member, StatusCodes.Status200OK, null, cancellationToken);
    }
}