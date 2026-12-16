using App.Api.Platform.Errors;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Members;

// REQ-SETUP-003: the checks and helpers the member changes share.
public static partial class MemberEndpoints
{
    private static IResult? MemberProblem(string? name, string? email)
    {
        if (MemberRules.NormaliseName(name) is null)
        {
            return ProblemResponses.Validation("name", NameMessage);
        }

        return MemberRules.NormaliseEmail(email) is null ? ProblemResponses.Validation("email", EmailMessage) : null;
    }

    /// <summary>Checks a roster line before it is written: team, pod, pay and one ASM per pod (AC-6).</summary>
    private static async Task<IResult?> LineProblemAsync(
        KeystoneDbContext database, Guid memberId, RosterLineRequest line, MonthKey from, MonthKey? until, CancellationToken cancellationToken)
    {
        if (!await database.Teams.AnyAsync(team => team.Id == line.TeamId, cancellationToken))
        {
            return ProblemResponses.Validation("teamId", TeamMessage);
        }

        if (PositionRules.RequiresPod(line.Position))
        {
            if (line.PodId is not { } podId)
            {
                return ProblemResponses.Validation("podId", PodNeededMessage);
            }

            if (!await database.Pods.AnyAsync(pod => pod.Id == podId && pod.TeamId == line.TeamId, cancellationToken))
            {
                return ProblemResponses.Validation("podId", PodNotInTeamMessage);
            }
        }

        if (!PodPay.IsValidFixedPay(line.FixedPay))
        {
            return ProblemResponses.Validation("fixedPay", PayMessage);
        }

        if (line.Position == Position.Manager && line.PodId is { } asmPod)
        {
            var fromDay = from.FirstDay;
            DateOnly? untilDay = until?.FirstDay;
            var clash = await database.Roster.AsNoTracking()
                .Where(other => other.PodId == asmPod && other.Position == Position.Manager && other.MemberId != memberId
                    && (untilDay == null || other.FromMonth <= untilDay)
                    && (other.UntilMonth == null || other.UntilMonth >= fromDay))
                .OrderBy(other => other.FromMonth)
                .Join(database.Members, other => other.MemberId, row => row.Id, (other, row) => new { other.FromMonth, row.Name })
                .FirstOrDefaultAsync(cancellationToken);
            if (clash is not null)
            {
                var podName = await database.Pods.Where(pod => pod.Id == asmPod).Select(pod => pod.Name).SingleAsync(cancellationToken);
                var month = MonthKey.FromFirstDay(clash.FromMonth) > from ? MonthKey.FromFirstDay(clash.FromMonth) : from;
                return ProblemResponses.Conflict(AsmTakenMessage(podName, clash.Name, month));
            }
        }

        return null;
    }

    private static RosterLine NewLine(Guid memberId, RosterLineRequest line, MonthKey from, MonthKey? until) => new()
    {
        Id = Guid.NewGuid(),
        MemberId = memberId,
        TeamId = line.TeamId,
        PodId = PositionRules.RequiresPod(line.Position) ? line.PodId : null,
        Position = line.Position,
        FixedPay = line.FixedPay,
        InPodPay = line.InPodPay,
        CanCloseDeals = line.CanCloseDeals,
        FromMonth = from.FirstDay,
        UntilMonth = until?.FirstDay,
    };

    private static void Apply(KeystoneDbContext database, List<RosterLine> lines, RosterPlanResult plan)
    {
        foreach (var (id, until) in plan.End)
        {
            lines.Single(line => line.Id == id).UntilMonth = until.FirstDay;
        }

        database.Roster.RemoveRange(lines.Where(line => plan.Drop.Contains(line.Id)));
    }

    private static RosterPeriod Period(RosterLine line) => new(line.Id, MonthKey.FromFirstDay(line.FromMonth), Until(line));

    private static MonthKey? Until(RosterLine line) => line.UntilMonth is { } until ? MonthKey.FromFirstDay(until) : null;

    private static object Snapshot(RosterLine line) => new
    {
        FromMonth = MonthKey.FromFirstDay(line.FromMonth).ToString(),
        UntilMonth = Until(line)?.ToString(),
        line.TeamId,
        line.PodId,
        Position = line.Position.ToString(),
        line.FixedPay,
        line.InPodPay,
        line.CanCloseDeals,
    };

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1862", Justification = "Translated to PostgreSQL lower(), like the unique index.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1304", Justification = "Translated to PostgreSQL lower(), like the unique index.")]
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1311", Justification = "Translated to PostgreSQL lower(), like the unique index.")]
    private static Task<bool> EmailTakenAsync(KeystoneDbContext database, string email, Guid? exceptId, CancellationToken cancellationToken)
    {
        var lower = email.ToLowerInvariant();
        return database.Members.AnyAsync(row => row.Email.ToLower() == lower && row.Id != exceptId, cancellationToken);
    }

    private static async Task<List<WeeklyOffChange>> CompanyWeeklyOffAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        (await database.CompanyWeeklyOff.AsNoTracking().ToListAsync(cancellationToken))
            .Select(row => new WeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.DayOfWeek)).ToList();

    private static async Task<DayOfWeek?> TeamDayAsync(KeystoneDbContext database, Guid? teamId, MonthKey month, CancellationToken cancellationToken)
    {
        var company = await CompanyWeeklyOffAsync(database, cancellationToken);
        if (teamId is not { } team)
        {
            return WeeklyOffSchedule.DayFor(month, company);
        }

        var teamChanges = (await database.TeamWeeklyOff.AsNoTracking().Where(row => row.TeamId == team).ToListAsync(cancellationToken))
            .Select(row => new TeamWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek));
        return TeamWeeklyOffSchedule.DayFor(month, teamChanges, company);
    }

    private static async Task<IResult> SaveAsync(MemberRequest context, Member member, int status, string? emailTaken, CancellationToken cancellationToken)
    {
        try
        {
            await context.Database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } && emailTaken is not null)
        {
            return ProblemResponses.Conflict(emailTaken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation })
        {
            // Two saves at once slipped past the checks; the database keeps lines apart and one ASM per pod.
            return ProblemResponses.Conflict("Someone else just changed this roster. Reload and try again.");
        }

        var detail = await ReadDetailAsync(context, member, cancellationToken);
        return status == StatusCodes.Status201Created ? Results.Created($"/api/members/{member.Id}", detail) : Results.Ok(detail);
    }
}