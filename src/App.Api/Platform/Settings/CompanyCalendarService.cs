using App.Domain.Common;
using App.Domain.Settings;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Settings;

/// <summary>The current company's calendar settings, read once per request and handed to domain rules as arguments.</summary>
public sealed record CompanyCalendarSettings(string Name, TimeZoneInfo TimeZone, int FinancialYearStartMonth, DateOnly Today)
{
    public MonthKey CurrentMonth => MonthKey.From(Today);

    public FinancialYear CurrentFinancialYear => FinancialYear.For(Today, FinancialYearStartMonth);
}

public sealed class CompanyCalendarService(KeystoneDbContext database, TimeProvider timeProvider)
{
    public async Task<CompanyCalendarSettings> GetAsync(CancellationToken cancellationToken)
    {
        var settings = await database.CompanySettings
            .AsNoTracking()
            .Select(row => new { row.Name, row.TimeZone, row.FinancialYearStartMonth })
            .SingleAsync(cancellationToken);
        var timeZone = CompanyCalendar.TryFindTimeZone(settings.TimeZone, out var zone) ? zone : TimeZoneInfo.Utc;
        return new CompanyCalendarSettings(
            settings.Name, timeZone, settings.FinancialYearStartMonth, CompanyCalendar.Today(timeProvider.GetUtcNow(), timeZone));
    }
}

/// <summary>
/// REQ-SETUP-001 AC-4: the financial-year start is locked once any target or deal exists. Targets and deals don't
/// exist yet, so this always answers "not locked"; the Plan and Deals features replace it with a real check.
/// </summary>
public interface IFinancialYearLock
{
    Task<bool> IsLockedAsync(CancellationToken cancellationToken);
}

public sealed class NoTargetsOrDealsYetLock : IFinancialYearLock
{
    public Task<bool> IsLockedAsync(CancellationToken cancellationToken) => Task.FromResult(false);
}