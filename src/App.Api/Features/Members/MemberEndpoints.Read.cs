using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Security;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Members;

// REQ-SETUP-003: the members list, one member's details and their change history.
public static partial class MemberEndpoints
{
    private static async Task<IResult> ListAsync(MemberRequest context, CancellationToken cancellationToken)
    {
        var (database, access, month) = (context.Database, await context.AccessAsync(cancellationToken), await context.MonthAsync(cancellationToken));
        var firstDay = month.FirstDay;

        var members = await database.Members.AsNoTracking()
            .OrderBy(row => row.Name)
            .Select(row => new { row.Id, row.Name, row.Email, row.JoinedDate, row.LeftDate, row.DesignationId, row.IsActive, row.LastLoginAt })
            .ToListAsync(cancellationToken);
        var designations = await DesignationOptionsAsync(database, cancellationToken);
        var designationNames = designations.ToDictionary(designation => designation.Id, designation => designation.Name);
        var lines = await database.Roster.AsNoTracking()
            .Where(line => line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Select(line => new { line.MemberId, line.TeamId, line.PodId, line.FixedPay, line.InPodPay })
            .ToListAsync(cancellationToken);

        // Weekly off this month: the member's own change, else their team's, else the company's (three queries in all).
        var companyDays = await CompanyWeeklyOffAsync(database, cancellationToken);
        var teamDays = (await database.TeamWeeklyOff.AsNoTracking().ToListAsync(cancellationToken))
            .ToLookup(row => row.TeamId, row => new TeamWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek));
        var memberDays = (await database.MemberWeeklyOff.AsNoTracking().ToListAsync(cancellationToken))
            .ToLookup(row => row.MemberId, row => new MemberWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek));
        var teams = await database.Teams.AsNoTracking().OrderBy(team => team.Name).Select(team => new { team.Id, team.Name }).ToListAsync(cancellationToken);
        var pods = await database.Pods.AsNoTracking().OrderBy(pod => pod.Name).Select(pod => new { pod.Id, pod.TeamId, pod.Name }).ToListAsync(cancellationToken);
        var teamNames = teams.ToDictionary(team => team.Id, team => team.Name);
        var podNames = pods.ToDictionary(pod => pod.Id, pod => pod.Name);
        var lineOf = lines.ToDictionary(line => line.MemberId);
        var memberNames = members.ToDictionary(row => row.Id, row => row.Name);

        var logins = await context.LoginsAsync(cancellationToken);
        var rows = new List<MemberRow>();
        foreach (var member in members)
        {
            // Someone removed from the company leaves the list at once; this month's Pod Pay still counts them.
            if (member.LeftDate is not null)
            {
                continue;
            }

            var line = lineOf.GetValueOrDefault(member.Id);
            var placement = new Placement(member.Id, line?.TeamId, line?.PodId);
            if (!access.CanView(placement))
            {
                continue;
            }

            rows.Add(new MemberRow(
                member.Id,
                member.Name,
                member.Email,
                member.JoinedDate,
                member.LeftDate,
                member.DesignationId,
                member.DesignationId is { } designationId ? designationNames.GetValueOrDefault(designationId) : null,
                line?.TeamId,
                line is null ? null : teamNames.GetValueOrDefault(line.TeamId),
                line?.PodId,
                line?.PodId is { } podId ? podNames.GetValueOrDefault(podId) : null,
                line is not null && access.CanViewPay(placement) ? line.FixedPay : null,
                line?.InPodPay,
                MemberWeeklyOffSchedule.DayFor(
                    month,
                    memberDays[member.Id],
                    line is null ? WeeklyOffSchedule.DayFor(month, companyDays) : TeamWeeklyOffSchedule.DayFor(month, teamDays[line.TeamId], companyDays)),
                member.Id == access.Viewer.MemberId,
                access.CanManage(placement),
                MemberRequest.SignInFor(member.IsActive, member.LastLoginAt, logins.GetValueOrDefault(member.Id))));
        }

        var summaries = new List<PodSummary>();
        foreach (var pod in pods.Where(pod => teamNames.ContainsKey(pod.TeamId) && access.CanViewPod(pod.TeamId, pod.Id)))
        {
            var podLines = lines.Where(line => line.PodId == pod.Id).ToList();
            var showPay = access.CanViewPodPay(pod.TeamId, pod.Id);
            var warnings = new List<string>();
            if (showPay)
            {
                warnings.AddRange(podLines
                    .Where(line => PodPay.AddsNothing(new PodPayLine(line.FixedPay, line.InPodPay)))
                    .Select(line => AddsNothingWarning(memberNames.GetValueOrDefault(line.MemberId, "Someone"))));
            }

            summaries.Add(new PodSummary(
                pod.TeamId,
                teamNames[pod.TeamId],
                pod.Id,
                pod.Name,
                showPay ? PodPay.For(podLines.Select(line => new PodPayLine(line.FixedPay, line.InPodPay))) : null,
                warnings));
        }

        var options = teams
            .Where(team => access.CanPlace(team.Id, null) || pods.Any(pod => pod.TeamId == team.Id && access.CanPlace(team.Id, pod.Id)))
            .Select(team => new TeamOption(
                team.Id,
                team.Name,
                pods.Where(pod => pod.TeamId == team.Id && access.CanPlace(team.Id, pod.Id)).Select(pod => new PodOption(pod.Id, pod.Name)).ToList()))
            .ToList();

        return Results.Ok(new MembersResponse(
            month.ToString(), access.HasManage, rows, summaries, options, designations, await context.CanManageLoginsAsync(cancellationToken)));
    }

    private static async Task<IResult> GetAsync(Guid memberId, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindVisibleAsync(memberId, cancellationToken);
        return problem ?? Results.Ok(await ReadDetailAsync(context, member!, cancellationToken));
    }

    private static async Task<MemberDetail> ReadDetailAsync(MemberRequest context, Member member, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var month = await context.MonthAsync(cancellationToken);
        var placement = await context.PlacementAsync(member.Id, cancellationToken);
        var canViewPay = access.CanViewPay(placement);

        var history = await database.Roster.AsNoTracking()
            .Where(line => line.MemberId == member.Id)
            .OrderByDescending(line => line.FromMonth)
            .ToListAsync(cancellationToken);
        var teamIds = history.Select(line => line.TeamId).Distinct().ToList();
        var podIds = history.Where(line => line.PodId != null).Select(line => line.PodId!.Value).Distinct().ToList();

        // Removed teams and pods still show their names in past months (REQ-SETUP-002 AC-7).
        var teamNames = await database.Teams.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AsNoTracking()
            .Where(team => teamIds.Contains(team.Id)).ToDictionaryAsync(team => team.Id, team => team.Name, cancellationToken);
        var podNames = await database.Pods.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AsNoTracking()
            .Where(pod => podIds.Contains(pod.Id)).ToDictionaryAsync(pod => pod.Id, pod => pod.Name, cancellationToken);

        var changes = await ChangesAsync(database, member.Id, canViewPay, cancellationToken);

        var weeklyOff = (await database.MemberWeeklyOff.AsNoTracking().Where(row => row.MemberId == member.Id).ToListAsync(cancellationToken))
            .Select(row => new MemberWeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.Choice, row.DayOfWeek))
            .ToList();
        var teamDay = await TeamDayAsync(database, placement.TeamId, month, cancellationToken);
        var current = MemberWeeklyOffSchedule.ChangeFor(month, weeklyOff);

        var designation = member.DesignationId is { } designationId
            ? await database.Designations.AsNoTracking().Where(row => row.Id == designationId).Select(row => row.Name).SingleOrDefaultAsync(cancellationToken)
            : null;

        var warnings = new List<string>();
        var now = history.FirstOrDefault(line => new RosterPeriod(line.Id, MonthKey.FromFirstDay(line.FromMonth), Until(line)).Covers(month));
        if (canViewPay && now is not null && PodPay.AddsNothing(new PodPayLine(now.FixedPay, now.InPodPay)))
        {
            warnings.Add(AddsNothingWarning(member.Name));
        }

        return new MemberDetail(
            member.Id,
            member.Name,
            member.Email,
            member.JoinedDate,
            member.LeftDate,
            member.DesignationId,
            designation,
            month.ToString(),
            member.Id == access.Viewer.MemberId,
            access.CanManage(placement),
            canViewPay,
            current?.Choice ?? MemberWeeklyOffChoice.TeamDefault,
            MemberWeeklyOffSchedule.DayFor(month, weeklyOff, teamDay),
            weeklyOff.Where(change => change.FromMonth > month).OrderBy(change => change.FromMonth)
                .Select(change => new MemberWeeklyOffChangeResponse(change.FromMonth.ToString(), change.Choice, change.Day)).ToList(),
            history.Select(line => new RosterLineResponse(
                line.Id,
                MonthKey.FromFirstDay(line.FromMonth).ToString(),
                Until(line)?.ToString(),
                line.TeamId,
                teamNames.GetValueOrDefault(line.TeamId, ""),
                line.PodId,
                line.PodId is { } podId ? podNames.GetValueOrDefault(podId) : null,
                canViewPay ? line.FixedPay : null,
                line.InPodPay)).ToList(),
            changes,
            warnings,
            MemberRequest.SignInFor(member.IsActive, member.LastLoginAt, (await context.LoginsAsync(cancellationToken)).GetValueOrDefault(member.Id)),
            await context.CanManageLoginsAsync(cancellationToken));
    }

    /// <summary>REQ-SETUP-008: the company's designations, for the picker and for names beside people.</summary>
    private static Task<List<DesignationOption>> DesignationOptionsAsync(KeystoneDbContext database, CancellationToken cancellationToken) =>
        database.Designations.AsNoTracking()
            .OrderBy(designation => designation.Name)
            .Select(designation => new DesignationOption(designation.Id, designation.Name))
            .ToListAsync(cancellationToken);

    /// <summary>REQ-SETUP-003b: the member's change history, from the audit log, with who made each change.</summary>
    private static async Task<IReadOnlyList<MemberChange>> ChangesAsync(
        KeystoneDbContext database, Guid memberId, bool canViewPay, CancellationToken cancellationToken)
    {
        string[] actions = ["member.created", "roster.changed", "member.updated", "member.weekly_off_changed", "member.removed_from_pod", "member.removed", "member.left"];
        var entries = await database.AuditLog.AsNoTracking()
            .Where(entry => entry.EntityType == "member" && entry.EntityId == memberId && actions.Contains(entry.Action))
            .Select(entry => new { entry.Action, entry.Before, entry.After, entry.CreatedAt, entry.CreatedBy })
            .ToListAsync(cancellationToken);

        // Names of whoever made the changes, and of teams and pods the lines mention, removed ones included.
        var actorIds = entries.Where(entry => entry.CreatedBy != null).Select(entry => entry.CreatedBy!.Value).Distinct().ToList();
        var actors = await database.Members.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AsNoTracking()
            .Where(row => actorIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var teams = await database.Teams.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AsNoTracking()
            .ToDictionaryAsync(team => team.Id, team => team.Name, cancellationToken);
        var pods = await database.Pods.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AsNoTracking()
            .ToDictionaryAsync(pod => pod.Id, pod => pod.Name, cancellationToken);

        return MemberHistory.Build(
            entries.Select(entry => new MemberAuditEntry(
                entry.Action, entry.Before, entry.After, entry.CreatedAt, entry.CreatedBy is { } by ? actors.GetValueOrDefault(by) : null)),
            teams,
            pods,
            canViewPay);
    }
}