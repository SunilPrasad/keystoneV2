using System.Globalization;

using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Organisation;
using App.Domain.Plan;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

/// <summary>
/// REQ-PLAN-001 Monthly pod target: each pod's target is the team's target multiple × its Pod Pay, unless overridden.
/// Targets and settings change for this month or later only.
/// </summary>
public static class TargetEndpoints
{
    public const string ViewDeniedMessage = "You don't have permission to see targets.";
    public const string SetDeniedMessage = "You don't have permission to set targets.";
    public const string ScopeDeniedMessage = "You can only set targets for your own part of the company.";
    public const string PastMonthMessage = "A target can't be changed for a past month.";
    public const string MonthMessage = "Choose a month.";
    public const string AmountMessage = "Enter a target of ₹0 or more, to the paisa.";
    public const string SettingsMessage =
        "Enter multiples above 0, to two decimals, rising from building to the target to excellent.";
    public const string TeamNotFoundMessage = "This team doesn't exist or isn't in your part of the company.";
    public const string PodNotFoundMessage = "This pod doesn't exist or isn't in your part of the company.";

    public static IEndpointRouteBuilder MapTargetEndpoints(this IEndpointRouteBuilder app)
    {
        var targets = app.MapGroup("/api/targets");
        targets.MapGet("/", GetAsync).RequirePermission(PermissionCodes.MembersView, ViewDeniedMessage);
        targets.MapPut("/pods/{podId:guid}/override", SetPodOverrideAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        targets.MapPut("/teams/{teamId:guid}/override", SetTeamOverrideAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        targets.MapPut("/teams/{teamId:guid}/settings", ChangeSettingsAsync).RequirePermission(PermissionCodes.TargetsSet, SetDeniedMessage);
        return app;
    }

    /// <summary>AC-11.</summary>
    public static string NoPodPayMessage(string pod, MonthKey month) =>
        $"{pod} has no Pod Pay in {Label(month)}, so its target is ₹0. Set an override or check the roster.";

    // ---- Read ----

    private static async Task<IResult> GetAsync(
        string? teamId,
        string? month,
        TargetRequest context,
        CancellationToken cancellationToken)
    {
        var currentMonth = await context.MonthAsync(cancellationToken);
        var wanted = currentMonth;
        if (!string.IsNullOrWhiteSpace(month) && !TryParseMonth(month, out wanted))
        {
            return ProblemResponses.Validation("month", MonthMessage);
        }

        Guid? team = null;
        if (!string.IsNullOrWhiteSpace(teamId))
        {
            if (!Guid.TryParse(teamId, out var parsed))
            {
                return ProblemResponses.NotFound(TeamNotFoundMessage);
            }

            team = parsed;
        }

        var response = await ReadAsync(context, team, wanted, cancellationToken);
        return response is null ? ProblemResponses.NotFound(TeamNotFoundMessage) : Results.Ok(response);
    }

    /// <summary>The screen for one team and month, or null when the team isn't one the viewer may see.</summary>
    private static async Task<TargetsResponse?> ReadAsync(
        TargetRequest context, Guid? teamId, MonthKey month, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var currentMonth = await context.MonthAsync(cancellationToken);
        var editable = month >= currentMonth;

        var teams = await database.Teams.AsNoTracking().OrderBy(team => team.Name).Select(team => new { team.Id, team.Name }).ToListAsync(cancellationToken);
        var pods = await database.Pods.AsNoTracking().OrderBy(pod => pod.Name).Select(pod => new { pod.Id, pod.TeamId, pod.Name }).ToListAsync(cancellationToken);
        var visibleTeams = teams
            .Where(team => access.CanViewTeam(team.Id) || pods.Any(pod => pod.TeamId == team.Id && access.CanViewPod(team.Id, pod.Id)))
            .Select(team => new TargetTeamOption(team.Id, team.Name))
            .ToList();

        var chosen = teamId is { } id ? visibleTeams.SingleOrDefault(team => team.Id == id) : visibleTeams.FirstOrDefault();
        if (chosen is null)
        {
            return teamId is null
                ? new TargetsResponse(currentMonth.ToString(), month.ToString(), editable, visibleTeams, null, null, null, [])
                : null;
        }

        var firstDay = month.FirstDay;
        var lines = await database.Roster.AsNoTracking()
            .Where(line => line.TeamId == chosen.Id && line.PodId != null
                && line.FromMonth <= firstDay && (line.UntilMonth == null || line.UntilMonth >= firstDay))
            .Join(database.Members, line => line.MemberId, member => member.Id, (line, member) => new
            {
                line.PodId,
                line.Position,
                line.FixedPay,
                line.InPodPay,
                member.Name,
            })
            .ToListAsync(cancellationToken);
        var changes = (await database.TeamTargetSettings.AsNoTracking().Where(row => row.TeamId == chosen.Id).ToListAsync(cancellationToken))
            .Select(ToDomain)
            .ToList();
        var overrides = await database.TargetOverrides.AsNoTracking()
            .Where(row => row.TeamId == chosen.Id && row.Month == firstDay)
            .Select(row => new { row.PodId, row.Amount })
            .ToListAsync(cancellationToken);

        var settings = PodTarget.SettingsFor(month, changes);
        var inForce = PodTarget.ChangeFor(month, changes);
        var rows = new List<PodTargetResponse>();
        var podTargetsUsed = new List<decimal>();
        foreach (var pod in pods.Where(pod => pod.TeamId == chosen.Id))
        {
            var podLines = lines.Where(line => line.PodId == pod.Id).ToList();
            var podPay = PodPay.For(podLines.Select(line => new PodPayLine(line.Position, line.FixedPay, line.InPodPay)));
            var computed = PodTarget.Computed(podPay, settings);
            var podOverride = overrides.SingleOrDefault(row => row.PodId == pod.Id)?.Amount;
            var used = PodTarget.Used(computed, podOverride);
            podTargetsUsed.Add(used);
            if (!access.CanViewPod(chosen.Id, pod.Id))
            {
                continue;
            }

            rows.Add(new PodTargetResponse(
                pod.Id,
                pod.Name,
                podLines.FirstOrDefault(line => line.Position == Position.Manager)?.Name,
                access.CanViewPodPay(chosen.Id, pod.Id) ? podPay : null,
                computed,
                podOverride,
                used,
                PodTarget.Zones(used, settings),
                editable && access.CanSetPod(chosen.Id, pod.Id),
                podPay == 0m && podOverride is null ? [NoPodPayMessage(pod.Name, month)] : []));
        }

        TeamTargetResponse? teamTarget = null;
        if (access.CanViewTeam(chosen.Id))
        {
            var teamOverride = overrides.SingleOrDefault(row => row.PodId == null)?.Amount;
            teamTarget = new TeamTargetResponse(
                podTargetsUsed.Sum(), teamOverride, PodTarget.TeamUsed(podTargetsUsed, teamOverride), editable && access.CanSetTeam(chosen.Id));
        }

        var settingsResponse = new TargetSettingsResponse(
            settings.Multiple,
            settings.BuildingFrom,
            settings.ExcellentFrom,
            inForce?.FromMonth.ToString(),
            access.CanSetTeam(chosen.Id),
            [.. changes.Where(change => change.FromMonth > month).OrderBy(change => change.FromMonth).Select(change =>
                new TargetSettingsChangeResponse(change.FromMonth.ToString(), change.Settings.Multiple, change.Settings.BuildingFrom, change.Settings.ExcellentFrom))]);

        return new TargetsResponse(currentMonth.ToString(), month.ToString(), editable, visibleTeams, chosen.Id, teamTarget, settingsResponse, rows);
    }

    // ---- Change ----

    private static async Task<IResult> SetPodOverrideAsync(
        Guid podId, TargetOverrideRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var database = context.Database;
        var access = await context.AccessAsync(cancellationToken);
        var pod = await database.Pods.AsNoTracking().SingleOrDefaultAsync(row => row.Id == podId, cancellationToken);
        if (pod is null || !access.CanViewPod(pod.TeamId, pod.Id))
        {
            return ProblemResponses.NotFound(PodNotFoundMessage);
        }

        if (!access.CanSetPod(pod.TeamId, pod.Id))
        {
            return Forbidden(ScopeDeniedMessage);
        }

        return await SetOverrideAsync(context, pod.TeamId, pod.Id, "pod", pod.Name, request, cancellationToken);
    }

    private static async Task<IResult> SetTeamOverrideAsync(
        Guid teamId, TargetOverrideRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var (team, problem) = await FindTeamToSetAsync(context, teamId, cancellationToken);
        return problem ?? await SetOverrideAsync(context, team!.Id, null, "team", team.Name, request, cancellationToken);
    }

    /// <summary>AC-3, AC-4, AC-5, AC-12: set or clear one override for this month or later.</summary>
    private static async Task<IResult> SetOverrideAsync(
        TargetRequest context,
        Guid teamId,
        Guid? podId,
        string entityType,
        string name,
        TargetOverrideRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryParseMonth(request.Month, out var month))
        {
            return ProblemResponses.Validation("month", MonthMessage);
        }

        if (month < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("month", PastMonthMessage);
        }

        if (request.Amount is { } amount && !PodTarget.IsValidAmount(amount))
        {
            return ProblemResponses.Validation("amount", AmountMessage);
        }

        var database = context.Database;
        var firstDay = month.FirstDay;
        var existing = await database.TargetOverrides
            .SingleOrDefaultAsync(row => row.TeamId == teamId && row.PodId == podId && row.Month == firstDay, cancellationToken);
        if (existing?.Amount == request.Amount)
        {
            return Results.Ok(await ReadAsync(context, teamId, month, cancellationToken));
        }

        if (request.Amount is not { } newAmount)
        {
            database.TargetOverrides.Remove(existing!);
        }
        else if (existing is null)
        {
            database.TargetOverrides.Add(new TargetOverride { Id = Guid.NewGuid(), TeamId = teamId, PodId = podId, Month = firstDay, Amount = newAmount });
        }
        else
        {
            existing.Amount = newAmount;
        }

        context.Audit.Add(
            "target.override_changed",
            entityType,
            podId ?? teamId,
            new { Name = name, Month = month.ToString(), Override = existing?.Amount },
            new { Name = name, Month = month.ToString(), Override = request.Amount });
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, teamId, month, cancellationToken));
    }

    /// <summary>AC-6, AC-12: change the team's settings from a month on; a second change for the same month replaces it.</summary>
    private static async Task<IResult> ChangeSettingsAsync(
        Guid teamId, TargetSettingsRequest request, TargetRequest context, CancellationToken cancellationToken)
    {
        var (team, problem) = await FindTeamToSetAsync(context, teamId, cancellationToken);
        if (problem is not null)
        {
            return problem;
        }

        if (!TryParseMonth(request.FromMonth, out var fromMonth))
        {
            return ProblemResponses.Validation("fromMonth", MonthMessage);
        }

        if (fromMonth < await context.MonthAsync(cancellationToken))
        {
            return ProblemResponses.Validation("fromMonth", PastMonthMessage);
        }

        var wanted = new TargetSettings(request.TargetMultiple, request.BuildingFrom, request.ExcellentFrom);
        if (!PodTarget.IsValid(wanted))
        {
            return ProblemResponses.Validation("targetMultiple", SettingsMessage);
        }

        var database = context.Database;
        var rows = await database.TeamTargetSettings.Where(row => row.TeamId == teamId).ToListAsync(cancellationToken);
        var before = PodTarget.SettingsFor(fromMonth, rows.Select(ToDomain));
        if (before == wanted)
        {
            return Results.Ok(await ReadAsync(context, teamId, fromMonth, cancellationToken));
        }

        var existing = rows.SingleOrDefault(row => row.FromMonth == fromMonth.FirstDay);
        if (existing is null)
        {
            existing = new TeamTargetSettings { TeamId = teamId, FromMonth = fromMonth.FirstDay };
            database.TeamTargetSettings.Add(existing);
        }

        existing.TargetMultiple = wanted.Multiple;
        existing.BuildingFrom = wanted.BuildingFrom;
        existing.ExcellentFrom = wanted.ExcellentFrom;
        context.Audit.Add("target.settings_changed", "team", teamId, Snapshot(team!.Name, fromMonth, before), Snapshot(team.Name, fromMonth, wanted));
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(context, teamId, fromMonth, cancellationToken));
    }

    // ---- Helpers ----

    private static async Task<(Team? Team, IResult? Problem)> FindTeamToSetAsync(
        TargetRequest context, Guid teamId, CancellationToken cancellationToken)
    {
        var access = await context.AccessAsync(cancellationToken);
        var team = await context.Database.Teams.AsNoTracking().SingleOrDefaultAsync(row => row.Id == teamId, cancellationToken);
        if (team is null || !access.CanViewTeam(team.Id))
        {
            return (null, ProblemResponses.NotFound(TeamNotFoundMessage));
        }

        return access.CanSetTeam(team.Id) ? (team, null) : (null, Forbidden(ScopeDeniedMessage));
    }

    private static TargetSettingsChange ToDomain(TeamTargetSettings row) =>
        new(MonthKey.FromFirstDay(row.FromMonth), new TargetSettings(row.TargetMultiple, row.BuildingFrom, row.ExcellentFrom));

    private static object Snapshot(string team, MonthKey fromMonth, TargetSettings settings) => new
    {
        Team = team,
        FromMonth = fromMonth.ToString(),
        settings.Multiple,
        settings.BuildingFrom,
        settings.ExcellentFrom,
    };

    private static IResult Forbidden(string message) =>
        Results.Problem(detail: message, statusCode: StatusCodes.Status403Forbidden, title: "Not allowed.");

    private static string Label(MonthKey month) => month.FirstDay.ToString("MMM-yyyy", CultureInfo.InvariantCulture);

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

/// <summary>The per-request context the target endpoints share: database, audit log, this month and the viewer's access.</summary>
public sealed class TargetRequest(
    KeystoneDbContext database,
    AuditLog audit,
    CompanyCalendarService calendar,
    MemberPermissions permissions,
    RequestTenantContext tenant)
{
    private MonthKey? _month;
    private TargetAccess? _access;

    public KeystoneDbContext Database => database;

    public AuditLog Audit => audit;

    public async Task<MonthKey> MonthAsync(CancellationToken cancellationToken) =>
        _month ??= (await calendar.GetAsync(cancellationToken)).CurrentMonth;

    internal async Task<TargetAccess> AccessAsync(CancellationToken cancellationToken) =>
        _access ??= await TargetAccess.LoadAsync(database, permissions, tenant, await MonthAsync(cancellationToken), cancellationToken);
}

/// <summary>
/// REQ-SETUP-001 AC-4: the financial year locks once someone records a target, here a target override or a change of
/// target settings (computed targets exist on their own and don't count). The Deals feature adds its own check.
/// </summary>
public sealed class TargetsOrDealsLock(KeystoneDbContext database) : IFinancialYearLock
{
    public async Task<bool> IsLockedAsync(CancellationToken cancellationToken) =>
        await database.TargetOverrides.AnyAsync(cancellationToken) || await database.TeamTargetSettings.AnyAsync(cancellationToken);
}