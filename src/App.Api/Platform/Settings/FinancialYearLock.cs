using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Settings;

/// <summary>
/// REQ-SETUP-001 AC-4: the financial year locks once the company has recorded a target or a deal: a target override, a
/// change of target settings (REQ-PLAN-001) or any deal, removed ones included (REQ-DEAL-001 AC-7). Computed targets
/// exist on their own and don't count.
/// </summary>
public sealed class FinancialYearLock(KeystoneDbContext database) : IFinancialYearLock
{
    public async Task<bool> IsLockedAsync(CancellationToken cancellationToken) =>
        await database.TargetOverrides.AnyAsync(cancellationToken)
        || await database.TeamTargetSettings.AnyAsync(cancellationToken)
        || await database.Deals.IgnoreQueryFilters([KeystoneDbContext.SoftDeleteFilter]).AnyAsync(cancellationToken);
}