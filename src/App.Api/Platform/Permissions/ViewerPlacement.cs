using App.Api.Platform.Roster;
using App.Domain.Common;
using App.Domain.Security;
using App.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Permissions;

/// <summary>Where a member sits in a month (team and pod), which Pod and Team scopes are judged against.</summary>
public static class ViewerPlacement
{
    public static async Task<Placement> InMonthAsync(
        KeystoneDbContext database, Guid memberId, MonthKey month, CancellationToken cancellationToken)
    {
        var line = await database.Roster.AsNoTracking()
            .Where(row => row.MemberId == memberId)
            .ActiveIn(month)
            .Select(row => new { row.TeamId, row.PodId })
            .FirstOrDefaultAsync(cancellationToken);
        return new Placement(memberId, line?.TeamId, line?.PodId);
    }
}