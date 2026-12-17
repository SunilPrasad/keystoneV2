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

    /// <summary>
    /// Checks a roster line before it is written: the team, the pod if there is one, and the pay. REQ-SETUP-008 AC-6:
    /// the pod is optional for everyone and a pod can have any mix of people.
    /// </summary>
    private static async Task<IResult?> LineProblemAsync(KeystoneDbContext database, RosterLineRequest line, CancellationToken cancellationToken)
    {
        if (!await database.Teams.AnyAsync(team => team.Id == line.TeamId, cancellationToken))
        {
            return ProblemResponses.Validation("teamId", TeamMessage);
        }

        if (line.PodId is { } podId && !await database.Pods.AnyAsync(pod => pod.Id == podId && pod.TeamId == line.TeamId, cancellationToken))
        {
            return ProblemResponses.Validation("podId", PodNotInTeamMessage);
        }

        return PodPay.IsValidFixedPay(line.FixedPay) ? null : ProblemResponses.Validation("fixedPay", PayMessage);
    }

    /// <summary>REQ-SETUP-008 AC-3: empty, or a designation from the company's list. Gives its name for the audit log.</summary>
    private static async Task<(string? Name, IResult? Problem)> DesignationAsync(
        KeystoneDbContext database, Guid? designationId, CancellationToken cancellationToken)
    {
        if (designationId is not { } id)
        {
            return (null, null);
        }

        var name = await database.Designations.Where(designation => designation.Id == id)
            .Select(designation => designation.Name)
            .SingleOrDefaultAsync(cancellationToken);
        return name is null ? (null, ProblemResponses.Validation("designationId", DesignationMessage)) : (name, null);
    }

    /// <summary>REQ-SETUP-008 AC-6: only someone in a pod can count toward Pod Pay.</summary>
    private static RosterLine NewLine(Guid memberId, RosterLineRequest line, MonthKey from, MonthKey? until) => new()
    {
        Id = Guid.NewGuid(),
        MemberId = memberId,
        TeamId = line.TeamId,
        PodId = line.PodId,
        FixedPay = line.FixedPay,
        InPodPay = line.PodId is not null && line.InPodPay,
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
        line.FixedPay,
        line.InPodPay,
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
            // Two saves at once slipped past the checks; the database keeps a member's lines apart.
            return ProblemResponses.Conflict("Someone else just changed this roster. Reload and try again.");
        }

        var detail = await ReadDetailAsync(context, member, cancellationToken);
        return status == StatusCodes.Status201Created ? Results.Created($"/api/members/{member.Id}", detail) : Results.Ok(detail);
    }
}