using App.Domain.Common;

namespace App.Domain.Organisation;

/// <summary>A roster line as "In pod since" needs it.</summary>
public readonly record struct PodPeriod(MonthKey From, MonthKey? Until, Guid? PodId);

/// <summary>
/// "In pod since" on the Members list (REQ-SETUP-003b): the month a member moved into the pod they are in now. A pay
/// rise or promotion inside the same pod starts a new roster line but doesn't restart it; only a gap or another pod does.
/// </summary>
public static class PodTenure
{
    public static MonthKey? InPodSince(IEnumerable<PodPeriod> lines, MonthKey month)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var ordered = lines.OrderByDescending(line => line.From).ToList();
        var current = ordered.FindIndex(line => line.From <= month && (line.Until is null || month <= line.Until.Value));
        if (current < 0 || ordered[current].PodId is not { } pod)
        {
            return null;
        }

        var since = ordered[current].From;
        for (var i = current + 1; i < ordered.Count; i++)
        {
            var earlier = ordered[i];
            var joinsOn = earlier.Until is { } until && until.AddMonths(1) == since;
            if (earlier.PodId != pod || !joinsOn)
            {
                break;
            }

            since = earlier.From;
        }

        return since;
    }
}