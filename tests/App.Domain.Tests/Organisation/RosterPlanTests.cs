using App.Domain.Common;
using App.Domain.Organisation;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

public sealed class RosterPlanTests
{
    private static MonthKey M(string month) => MonthKey.Parse(month);

    [Fact, Trait("AC", "REQ-SETUP-003 AC-4")]
    public void A_change_from_november_ends_the_april_line_in_october()
    {
        // Rahul: ASM in Pod A at 40,000 from Apr-2026; 45,000 from Nov-2026.
        var april = new RosterPeriod(Guid.NewGuid(), M("2026-04"), null);

        var plan = RosterPlan.ChangeFrom(M("2026-11"), [april]);

        plan.End.Should().Equal((april.Id, M("2026-10")));
        plan.Drop.Should().BeEmpty();
        new RosterPeriod(april.Id, april.From, M("2026-10")).Covers(M("2026-10")).Should().BeTrue("October still uses 40,000");
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-9")]
    public void A_change_replaces_lines_that_start_in_or_after_its_month_so_lines_never_overlap()
    {
        var april = new RosterPeriod(Guid.NewGuid(), M("2026-04"), M("2026-10"));
        var november = new RosterPeriod(Guid.NewGuid(), M("2026-11"), null);

        var plan = RosterPlan.ChangeFrom(M("2026-09"), [april, november]);

        plan.End.Should().Equal((april.Id, M("2026-08")));
        plan.Drop.Should().Equal(november.Id);
    }

    [Fact, Trait("AC", "REQ-SETUP-003 AC-5")]
    public void Leaving_in_november_keeps_november_and_nothing_after()
    {
        // Priya leaves on 30-Nov-2026: in November's Pod Pay, not December's.
        var line = new RosterPeriod(Guid.NewGuid(), M("2026-04"), null);
        var later = new RosterPeriod(Guid.NewGuid(), M("2027-01"), null);

        var plan = RosterPlan.Leave(M("2026-11"), [line, later]);

        plan.End.Should().Equal((line.Id, M("2026-11")));
        plan.Drop.Should().Equal(later.Id);
    }
}