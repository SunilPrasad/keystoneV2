using System.Net;

using App.Api.Platform.Audit;
using App.Api.Platform.Authentication;
using App.Api.Platform.Email;
using App.Api.Platform.Errors;
using App.Api.Platform.Tenancy;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace App.Api.Features.Invitations;

// REQ-SETUP-005: send, resend and cancel an invitation.
public static partial class InvitationEndpoints
{
    /// <summary>
    /// AC-2 and AC-5: emails a one-time link that expires after the company's setting (default 7 days). Sending again
    /// cancels the earlier link first. Nothing is saved unless the email was sent.
    /// </summary>
    private static async Task<IResult> SendAsync(
        Guid memberId,
        KeystoneDbContext database,
        SignInService signIn,
        MemberLogins logins,
        IEmailSender email,
        IOptions<WebAppOptions> webApp,
        RequestTenantContext tenant,
        AuditLog audit,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == memberId, cancellationToken);
        if (member is null)
        {
            return ProblemResponses.NotFound(NotFoundMessage);
        }

        if (member.LeftDate is not null)
        {
            return ProblemResponses.Conflict(LeftMessage(member.Name));
        }

        if (!member.IsActive)
        {
            return ProblemResponses.Conflict(InactiveMessage(member.Name));
        }

        if ((await logins.ForMemberAsync(member.Id, cancellationToken)).Status == LoginStatus.Joined)
        {
            return ProblemResponses.Conflict(AlreadyJoinedMessage(member.Name));
        }

        if (await signIn.EmailUsedElsewhereAsync(member.Email, cancellationToken))
        {
            return ProblemResponses.Conflict(EmailElsewhereMessage);
        }

        var company = await database.CompanySettings.AsNoTracking()
            .Select(settings => new { settings.Name, settings.InvitationExpiryDays })
            .SingleAsync(cancellationToken);
        var inviter = await database.Members.AsNoTracking()
            .Where(row => row.Id == tenant.Required.MemberId).Select(row => row.Name).SingleAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var expiresAt = InvitationRules.ExpiresAt(now, company.InvitationExpiryDays);

        // At most one pending invitation per email (database rule), so the old one is cancelled in its own save
        // first, inside one transaction with the new one.
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var pending = await PendingAsync(database, member.Id, cancellationToken);
        foreach (var old in pending)
        {
            old.Status = InvitationStatus.Cancelled;
        }

        await signIn.RemoveInvitationLinksAsync([.. pending.Select(old => old.Id)], cancellationToken);
        await database.SaveChangesAsync(cancellationToken);

        var invitation = new Invitation
        {
            Id = Guid.NewGuid(),
            MemberId = member.Id,
            Email = member.Email,
            TokenHash = "",
            Status = InvitationStatus.Pending,
            ExpiresAt = expiresAt,
        };
        database.Invitations.Add(invitation);
        var (token, tokenHash) = signIn.AddInvitationLink(invitation.Id, member.Id, member.Email, expiresAt);
        invitation.TokenHash = tokenHash;
        audit.Add(
            pending.Count > 0 ? "invitation.resent" : "invitation.sent",
            "member",
            member.Id,
            null,
            new { member.Email, ExpiresAt = expiresAt });
        await database.SaveChangesAsync(cancellationToken);

        try
        {
            await email.SendAsync(InvitationEmail(member, inviter, company.Name, token, expiresAt, webApp.Value), cancellationToken);
        }
        catch (EmailNotSentException)
        {
            // The transaction is rolled back: no invitation, and an earlier link still works.
            return Results.Problem(detail: NotSentMessage, statusCode: StatusCodes.Status503ServiceUnavailable, title: "Email not sent.");
        }

        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(await AccessAsync(member, logins, cancellationToken));
    }

    /// <summary>The pending link stops working at once (AC-5).</summary>
    private static async Task<IResult> CancelAsync(
        Guid memberId, KeystoneDbContext database, SignInService signIn, MemberLogins logins, AuditLog audit, CancellationToken cancellationToken)
    {
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == memberId, cancellationToken);
        if (member is null)
        {
            return ProblemResponses.NotFound(NotFoundMessage);
        }

        var pending = await PendingAsync(database, member.Id, cancellationToken);
        if (pending.Count == 0)
        {
            return ProblemResponses.Conflict(NothingToCancelMessage(member.Name));
        }

        foreach (var invitation in pending)
        {
            invitation.Status = InvitationStatus.Cancelled;
        }

        await signIn.RemoveInvitationLinksAsync([.. pending.Select(invitation => invitation.Id)], cancellationToken);
        audit.Add("invitation.cancelled", "member", member.Id, new { member.Email }, null);
        await database.SaveChangesAsync(cancellationToken);
        return Results.Ok(await AccessAsync(member, logins, cancellationToken));
    }

    /// <summary>The invitation email, in plain text and HTML. The link is the only secret in it.</summary>
    private static EmailMessage InvitationEmail(
        Member member, string inviter, string company, string token, DateTimeOffset expiresAt, WebAppOptions webApp)
    {
        var baseUrl = webApp.PublicUrl?.TrimEnd('/')
            ?? throw new EmailNotSentException("WebApp:PublicUrl isn't set, so the email can't link to Keystone.");
        var link = $"{baseUrl}/invitation/{token}";
        var expires = expiresAt.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
        var subject = $"{inviter} invited you to {company} on Keystone";
        var text = $"""
            Hi {member.Name},

            {inviter} has invited you to join {company} on Keystone.

            Choose your password here: {link}

            The link works once and expires on {expires} (UTC).
            """;
        var html = $"""
            <p>Hi {WebUtility.HtmlEncode(member.Name)},</p>
            <p>{WebUtility.HtmlEncode(inviter)} has invited you to join {WebUtility.HtmlEncode(company)} on Keystone.</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">Choose your password</a></p>
            <p>The link works once and expires on {expires} (UTC).</p>
            """;
        return new EmailMessage(member.Email, subject, text, html);
    }
}