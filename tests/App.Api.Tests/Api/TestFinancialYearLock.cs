using App.Api.Platform.Settings;

namespace App.Api.Tests.Api;

/// <summary>Stands in for the targets-or-deals check until those features exist.</summary>
public sealed class TestFinancialYearLock : IFinancialYearLock
{
    public bool Locked { get; set; }

    public Task<bool> IsLockedAsync(CancellationToken cancellationToken) => Task.FromResult(Locked);
}