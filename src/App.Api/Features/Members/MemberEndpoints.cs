using System.Globalization;

using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Security;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Members;

/// <summary>REQ-SETUP-003 Members and roster.</summary>
public static class MemberEndpoints
{
    public const string ViewDeniedMessage = "You don't have permission to see members.";
    public const string ManageDeniedMessage = "You don't have permission to manage members.";
    public const string OwnLineMessage = "Ask someone else to change your own pay or position.";
    public const string NotFoundMessage = "This member doesn't exist or isn't in your part of the company.";
    public const string NameMessage = "Enter the member's name.";
    public const string EmailMessage = "Enter a valid email address.";
    public const string ChangePastMonthMessage = "A change can't start in a past month.";
    public const string PayMessage = "Enter fixed pay of 0 or more, to the paisa.";
    public const string PodNeededMessage = "Choose a pod. Only a Senior Manager sits over the whole team without one.";
    public const string PodNotInTeamMessage = "Choose a pod in this team.";
    public const string TeamMessage = "Choose a team.";
    public const string FromMonthMessage = "Choose the month the change starts.";
    public const string PlaceDeniedMessage = "You can only place members in your own part of the company.";
    public const string DayNeededMessage = "Choose the member's weekly off day.";
    public const string PastMonthMessage = "A weekly off day change can't start in a past month.";
    public const string NotInPodMessage = "This member isn't in a pod.";

    public static void MapMemberEndpoints(this IEndpointRouteBuilder app)
    {
        var members = app.MapGroup("/api/members");
        members.MapGet("/", ListAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        members.MapGet("/{memberId:guid}", GetAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        members.MapPost("/", AddAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPut("/{memberId:guid}", UpdateAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/roster", ChangeRosterAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/remove-from-pod", RemoveFromPodAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPost("/{memberId:guid}/remove", RemoveFromCompanyAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
        members.MapPut("/{memberId:guid}/weekly-off", ChangeWeeklyOffAsync).RequirePermission(PermissionCodes.MembersManage, ManageDeniedMessage);
    }

    public static string EmailTakenMessage(string email) => $"Someone in this company already uses {email}.";

    public static string AsmTakenMessage(string pod, string asm, MonthKey month) =>
        $"{pod} already has an ASM ({asm}) in {Label(month)}.";

    public static string NoAsmWarning(string pod, MonthKey month) => $"{pod} has no ASM in {Label(month)}.";

    public static string AddsNothingWarning(string name) =>
        $"{name} adds nothing to Pod Pay, so the pod's target won't include them.";

    public static string LeftCompanyMessage(string name) => $"{name} has been removed from the company.";

    /// <summary>"Nov-2026", as messages show months.</summary>
    public static string Label(MonthKey month) => month.FirstDay.ToString("MMM-yyyy", CultureInfo.InvariantCulture);

    // ---- Read ----

    private static async Task<IResult> ListAsync(MemberRequest context, CancellationToken cancellationToken)
    {
        var (database, access, month) = (context.Database, await context.AccessAsync(cancellationToken), await context.MonthAsync(cancellationToken));
        var firstDay = month.FirstDay;

        var members = await database.Members.AsNoTracking()
            .OrderBy(row => row.Name)
            .Select(row => new { row.Id, row.Name, row.Email, row.JoinedDate, row.LeftDate })
            .ToListAsync(cancellationToken);
        var lines = await database.Roster.AsNoTracking()
            .Where(line => line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Select(line => new { line.MemberId, line.TeamId, line.PodId, line.Position, line.FixedPay, line.InPodPay, line.CanCloseDeals })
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
                line?.TeamId,
                line is null ? null : teamNames.GetValueOrDefault(line.TeamId),
                line?.PodId,
                line?.PodId is { } podId ? podNames.GetValueOrDefault(podId) : null,
                line?.Position,
                line is not null && access.CanViewPay(placement) ? line.FixedPay : null,
                line?.InPodPay,
                line?.CanCloseDeals,
                MemberWeeklyOffSchedule.DayFor(
                    month,
                    memberDays[member.Id],
                    line is null ? WeeklyOffSchedule.DayFor(month, companyDays) : TeamWeeklyOffSchedule.DayFor(month, teamDays[line.TeamId], companyDays)),
                member.Id == access.Viewer.MemberId,
                access.CanManage(placement)));
        }

        var summaries = new List<PodSummary>();
        foreach (var pod in pods.Where(pod => teamNames.ContainsKey(pod.TeamId) && access.CanViewPod(pod.TeamId, pod.Id)))
        {
            var podLines = lines.Where(line => line.PodId == pod.Id).ToList();
            var asm = podLines.FirstOrDefault(line => line.Position == Position.Manager);
            var showPay = access.CanViewPodPay(pod.TeamId, pod.Id);
            var warnings = new List<string>();
            if (asm is null)
            {
                warnings.Add(NoAsmWarning(pod.Name, month));
            }

            if (showPay)
            {
                warnings.AddRange(podLines
                    .Where(line => PodPay.AddsNothing(new PodPayLine(line.Position, line.FixedPay, line.InPodPay)))
                    .Select(line => AddsNothingWarning(memberNames.GetValueOrDefault(line.MemberId, "Someone"))));
            }

            summaries.Add(new PodSummary(
                pod.TeamId,
                teamNames[pod.TeamId],
                pod.Id,
                pod.Name,
                asm is null ? null : memberNames.GetValueOrDefault(asm.MemberId),
                showPay ? PodPay.For(podLines.Select(line => new PodPayLine(line.Position, line.FixedPay, line.InPodPay))) : null,
                warnings));
        }

        var options = teams
            .Where(team => access.CanPlace(team.Id, null) || pods.Any(pod => pod.TeamId == team.Id && access.CanPlace(team.Id, pod.Id)))
            .Select(team => new TeamOption(
                team.Id,
                team.Name,
                pods.Where(pod => pod.TeamId == team.Id && access.CanPlace(team.Id, pod.Id)).Select(pod => new PodOption(pod.Id, pod.Name)).ToList()))
            .ToList();

        return Results.Ok(new MembersResponse(month.ToString(), access.HasManage, rows, summaries, options));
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

        var warnings = new List<string>();
        var now = history.FirstOrDefault(line => new RosterPeriod(line.Id, MonthKey.FromFirstDay(line.FromMonth), Until(line)).Covers(month));
        if (canViewPay && now is not null && PodPay.AddsNothing(new PodPayLine(now.Position, now.FixedPay, now.InPodPay)))
        {
            warnings.Add(AddsNothingWarning(member.Name));
        }

        return new MemberDetail(
            member.Id,
            member.Name,
            member.Email,
            member.JoinedDate,
            member.LeftDate,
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
                line.Position,
                canViewPay ? line.FixedPay : null,
                line.InPodPay,
                line.CanCloseDeals)).ToList(),
            changes,
            warnings);
    }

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

    // ---- Change ----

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
            if (!TryParseMonth(startText, out start))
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
            return Forbidden(PlaceDeniedMessage);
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

    private static async Task<IResult> ChangeRosterAsync(Guid memberId, RosterChangeRequest request, MemberRequest context, CancellationToken cancellationToken)
    {
        var (member, problem) = await context.FindManagedAsync(memberId, cancellationToken, ownChangeRefused: true);
        if (problem is not null)
        {
            return problem;
        }

        if (!TryParseMonth(request.FromMonth, out var from))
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
            return Forbidden(PlaceDeniedMessage);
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

        if (!TryParseMonth(request.FromMonth, out var from))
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

    // ---- Rules shared by the changes ----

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

    internal static IResult Forbidden(string message) =>
        Results.Problem(detail: message, statusCode: StatusCodes.Status403Forbidden, title: "Not allowed.");

    private static bool TryParseMonth(string? text, out MonthKey month)
    {
        month = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        try
        {
            month = MonthKey.Parse(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}