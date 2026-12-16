using System.Globalization;

using App.Api.Platform.Audit;
using App.Api.Platform.Errors;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Domain.Settings;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using FluentValidation;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Company;

/// <summary>REQ-SETUP-001 Company settings.</summary>
public static class CompanyEndpoints
{
    public const string DeniedMessage = "You don't have permission to change company settings.";
    public const string LockedMessage = "The financial year can't be changed after targets or deals are recorded.";
    public const string PastMonthMessage = "A weekly off day change can't start in a past month.";

    public static void MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var company = app.MapGroup("/api/company");
        company.MapGet("/summary", GetSummaryAsync).RequireAnyMember();
        company.MapGet("/settings", GetSettingsAsync).RequirePermission(PermissionCodes.SettingsManage, DeniedMessage);
        company.MapPut("/settings", UpdateSettingsAsync).RequirePermission(PermissionCodes.SettingsManage, DeniedMessage);
    }

    private static async Task<IResult> GetSummaryAsync(CompanyCalendarService calendar, CancellationToken cancellationToken)
    {
        var settings = await calendar.GetAsync(cancellationToken);
        return Results.Ok(new CompanySummaryResponse(
            settings.Name, settings.CurrentFinancialYear.Label, settings.CurrentMonth.ToString()));
    }

    private static async Task<IResult> GetSettingsAsync(
        KeystoneDbContext database, CompanyCalendarService calendar, IFinancialYearLock financialYearLock, CancellationToken cancellationToken) =>
        Results.Ok(await ReadAsync(database, calendar, financialYearLock, cancellationToken));

    private static async Task<IResult> UpdateSettingsAsync(
        UpdateCompanySettingsRequest request,
        IValidator<UpdateCompanySettingsRequest> validator,
        KeystoneDbContext database,
        CompanyCalendarService calendar,
        IFinancialYearLock financialYearLock,
        AuditLog audit,
        RequestTenantContext tenant,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Results.ValidationProblem(validation.ToDictionary(), detail: validation.Errors[0].ErrorMessage);
        }

        var today = (await calendar.GetAsync(cancellationToken)).CurrentMonth;
        var fromMonth = MonthKey.Parse(request.WeeklyOffFromMonth!);
        var settings = await database.CompanySettings.SingleAsync(cancellationToken);
        var changes = await database.CompanyWeeklyOff.ToListAsync(cancellationToken);
        var before = Snapshot(settings, WeeklyOffSchedule.DayFor(fromMonth, ToDomain(changes)), fromMonth);

        var name = CompanyNameRules.Normalise(request.Name)!;
        var weeklyOffChanges = WeeklyOffSchedule.DayFor(fromMonth, ToDomain(changes)) != request.WeeklyOffDay;
        var anyChange = name != settings.Name
            || request.TimeZone != settings.TimeZone
            || request.FinancialYearStartMonth != settings.FinancialYearStartMonth
            || weeklyOffChanges;
        if (!anyChange)
        {
            return Results.Ok(await ReadAsync(database, calendar, financialYearLock, cancellationToken));
        }

        if (weeklyOffChanges && fromMonth < today)
        {
            return ProblemResponses.Validation("weeklyOffFromMonth", PastMonthMessage);
        }

        if (request.FinancialYearStartMonth != settings.FinancialYearStartMonth
            && await financialYearLock.IsLockedAsync(cancellationToken))
        {
            return ProblemResponses.Conflict(LockedMessage);
        }

        settings.Name = name;
        settings.TimeZone = request.TimeZone!;
        settings.FinancialYearStartMonth = request.FinancialYearStartMonth;
        settings.UpdatedAt = timeProvider.GetUtcNow();
        settings.UpdatedBy = tenant.Required.MemberId;

        if (weeklyOffChanges)
        {
            var existing = changes.SingleOrDefault(change => change.FromMonth == fromMonth.FirstDay);
            if (existing is null)
            {
                database.CompanyWeeklyOff.Add(new CompanyWeeklyOff { FromMonth = fromMonth.FirstDay, DayOfWeek = request.WeeklyOffDay });
            }
            else
            {
                existing.DayOfWeek = request.WeeklyOffDay;
            }
        }

        audit.Add("company_settings.updated", "company", tenant.Required.TenantId, before, Snapshot(settings, request.WeeklyOffDay, fromMonth));
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await ReadAsync(database, calendar, financialYearLock, cancellationToken));
    }

    private static async Task<CompanySettingsResponse> ReadAsync(
        KeystoneDbContext database, CompanyCalendarService calendar, IFinancialYearLock financialYearLock, CancellationToken cancellationToken)
    {
        var current = await calendar.GetAsync(cancellationToken);
        var settings = await database.CompanySettings.AsNoTracking().SingleAsync(cancellationToken);
        var changes = ToDomain(await database.CompanyWeeklyOff.AsNoTracking().ToListAsync(cancellationToken));
        var upcoming = changes
            .Where(change => change.FromMonth > current.CurrentMonth)
            .OrderBy(change => change.FromMonth)
            .Select(change => new WeeklyOffChangeResponse(change.FromMonth.ToString(), change.Day))
            .ToList();

        return new CompanySettingsResponse(
            settings.Name,
            settings.TimeZone,
            settings.FinancialYearStartMonth,
            await financialYearLock.IsLockedAsync(cancellationToken),
            current.CurrentFinancialYear.Label,
            current.CurrentMonth.ToString(),
            WeeklyOffSchedule.DayFor(current.CurrentMonth, changes),
            upcoming);
    }

    private static List<WeeklyOffChange> ToDomain(IEnumerable<CompanyWeeklyOff> rows) =>
        rows.Select(row => new WeeklyOffChange(MonthKey.FromFirstDay(row.FromMonth), row.DayOfWeek)).ToList();

    private static object Snapshot(CompanySettings settings, DayOfWeek? weeklyOffDay, MonthKey fromMonth) => new
    {
        settings.Name,
        settings.TimeZone,
        settings.FinancialYearStartMonth,
        WeeklyOffDay = weeklyOffDay?.ToString(),
        WeeklyOffFromMonth = fromMonth.ToString(),
    };

    internal static string Format(MonthKey month) => month.ToString().ToString(CultureInfo.InvariantCulture);
}