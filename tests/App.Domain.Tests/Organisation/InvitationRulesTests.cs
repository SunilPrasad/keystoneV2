using App.Domain.Organisation;
using App.Domain.Security;

using FluentAssertions;

namespace App.Domain.Tests.Organisation;

/// <summary>REQ-SETUP-005 Invite and sign in.</summary>
public sealed class InvitationRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero);

    [Theory, Trait("AC", "REQ-SETUP-005 AC-2")]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(7, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void The_expiry_setting_is_1_to_30_days(int days, bool valid) =>
        InvitationRules.IsValidExpiryDays(days).Should().Be(valid);

    [Fact, Trait("AC", "REQ-SETUP-005 AC-2")]
    public void A_link_sent_now_expires_after_the_setting() =>
        InvitationRules.ExpiresAt(Now, 7).Should().Be(Now.AddDays(7));

    [Theory, Trait("AC", "REQ-SETUP-005 AC-5")]
    [InlineData(InvitationStatus.Pending, 1, true)]
    [InlineData(InvitationStatus.Pending, 0, false)]
    [InlineData(InvitationStatus.Accepted, 1, false)]
    [InlineData(InvitationStatus.Cancelled, 1, false)]
    public void A_link_works_only_while_pending_and_not_expired(InvitationStatus status, int hoursLeft, bool usable) =>
        InvitationRules.IsUsable(status, Now.AddHours(hoursLeft), Now).Should().Be(usable);

    [Theory, Trait("AC", "REQ-SETUP-005 AC-1")]
    [InlineData(true, null, 0, LoginStatus.Joined)]
    [InlineData(false, null, 0, LoginStatus.NotInvited)]
    [InlineData(false, InvitationStatus.Pending, 1, LoginStatus.Invited)]
    [InlineData(false, InvitationStatus.Pending, 0, LoginStatus.Expired)]
    [InlineData(false, InvitationStatus.Cancelled, 1, LoginStatus.NotInvited)]
    public void Status_comes_from_the_login_and_the_latest_invitation(bool hasLogin, InvitationStatus? latest, int hoursLeft, LoginStatus expected) =>
        InvitationRules.StatusFor(hasLogin, latest, latest is null ? null : Now.AddHours(hoursLeft), Now).Should().Be(expected);

    [Fact, Trait("AC", "REQ-SETUP-005 AC-7")]
    public void Only_the_last_active_admin_is_kept_active()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();

        AccessRules.LeavesNoActiveAdmin([first], first).Should().BeTrue();
        AccessRules.LeavesNoActiveAdmin([first, second], first).Should().BeFalse();
        AccessRules.LeavesNoActiveAdmin([first], second).Should().BeFalse();
    }
}