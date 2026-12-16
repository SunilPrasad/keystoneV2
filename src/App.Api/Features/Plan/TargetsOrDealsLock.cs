using App.Api.Platform.Settings;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Features.Plan;

/// <summary>
/// REQ-SETUP-001 AC-4: the financial year locks once someone records a target, here a target override or a change of
/// target settings (computed targets exist on their own and don't count). The Deals feature adds its own check.
/// </summary>
public sealed class TargetsOrDealsLock(KeystoneDbContext database) : IFinancialYearLock
{
    public async Task<bool> IsLockedAsync(CancellationToken cancellationToken) =>
        await database.TargetOverrides.AnyAsync(cancellationToken) || await database.TeamTargetSettings.AnyAsync(cancellationToken);
}