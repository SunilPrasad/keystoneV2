using App.Api.Platform.Audit;
using App.Api.Platform.Permissions;
using App.Api.Platform.Settings;
using App.Api.Platform.Targets;
using App.Api.Platform.Tenancy;
using App.Domain.Common;
using App.Infrastructure.Persistence;

namespace App.Api.Features.Plan;

/// <summary>The per-request context the target endpoints share: database, audit log, this month and the viewer's access.</summary>
public sealed class TargetRequest(
    KeystoneDbContext database,
    AuditLog audit,
    CompanyCalendarService calendar,
    MemberPermissions permissions,
    RequestTenantContext tenant,
    TeamTargets targets)
{
    private MonthKey? _month;
    private TargetAccess? _access;

    public KeystoneDbContext Database => database;

    public AuditLog Audit => audit;

    /// <summary>Works out pod and team targets.</summary>
    public TeamTargets Targets => targets;

    public async Task<MonthKey> MonthAsync(CancellationToken cancellationToken) =>
        _month ??= (await calendar.GetAsync(cancellationToken)).CurrentMonth;

    internal async Task<TargetAccess> AccessAsync(CancellationToken cancellationToken) =>
        _access ??= await TargetAccess.LoadAsync(database, permissions, tenant, await MonthAsync(cancellationToken), cancellationToken);
}