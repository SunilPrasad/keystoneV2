using App.Api.Platform.Audit;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Targets;
using App.Api.Platform.Tenancy;
using App.Infrastructure.Persistence;

namespace App.Api.Features.Deals;

/// <summary>The per-request context the deal endpoints share: database, audit log, the company calendar, targets and access.</summary>
public sealed class DealRequestContext(
    KeystoneDbContext database,
    AuditLog audit,
    CompanyCalendarService calendar,
    MemberPermissions permissions,
    RequestTenantContext tenant,
    TeamTargets targets)
{
    private CompanyCalendarSettings? _calendar;
    private DealAccess? _access;

    public KeystoneDbContext Database => database;

    public AuditLog Audit => audit;

    public TeamTargets Targets => targets;

    /// <summary>Today and this month in the company's time zone.</summary>
    public async Task<CompanyCalendarSettings> CalendarAsync(CancellationToken cancellationToken) =>
        _calendar ??= await calendar.GetAsync(cancellationToken);

    internal async Task<DealAccess> AccessAsync(CancellationToken cancellationToken) =>
        _access ??= await DealAccess.LoadAsync(database, permissions, tenant, (await CalendarAsync(cancellationToken)).CurrentMonth, cancellationToken);
}