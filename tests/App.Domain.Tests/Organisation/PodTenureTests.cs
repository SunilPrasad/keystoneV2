using App.Domain.Common;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class PodTenureTests
{
    private static readonly Guid PodA = Guid.NewGuid();
    private static readonly Guid PodB = Guid.NewGuid();
    private static readonly MonthKey December = MonthKey.Parse("2026-12");

    private static MonthKey M(string month) => MonthKey.Parse(month);

    [Fact, Trait("AC", "REQ-SETUP-003b AC-1")]
    public void A_pay_rise_in_the_same_pod_does_not_restart_it()
    {
        PodPeriod[] rahul = [new(M("2026-04"), M("2026-10"), PodA), new(M("2026-11"), null, PodA)];

        PodTenure.InPodSince(rahul, December).Should().Be(M("2026-04"));
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-1")]
    public void A_move_to_another_pod_starts_it_again()
    {
        PodPeriod[] priya = [new(M("2026-04"), M("2026-08"), PodA), new(M("2026-09"), null, PodB)];

        PodTenure.InPodSince(priya, December).Should().Be(M("2026-09"));
    }

    [Fact, Trait("AC", "REQ-SETUP-003b AC-1")]
    public void Nobody_is_in_a_pod_without_a_pod_line_this_month()
    {
        PodPeriod[] seniorManager = [new(M("2026-04"), null, null)];
        PodPeriod[] left = [new(M("2026-04"), M("2026-11"), PodA)];

        PodTenure.InPodSince(seniorManager, December).Should().BeNull();
        PodTenure.InPodSince(left, December).Should().BeNull();
    }
}