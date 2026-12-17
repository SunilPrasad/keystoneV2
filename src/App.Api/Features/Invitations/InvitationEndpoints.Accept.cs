using App.Api.Platform.Audit;
using App.Api.Platform.Authentication;
using App.Api.Platform.Errors;
using App.Domain.Organisation;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace App.Api.Features.Invitations;

// REQ-SETUP-005: the accept page, opened from the email before anyone is signed in.
public static partial class InvitationEndpoints
{
    /// <summary>What the accept page shows: who is invited, to which company, and the password rule.</summary>
    private static async Task<IResult> OpenAsync(
        string token, KeystoneDbContext database, SignInService signIn, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var (_, invitation, member) = await FindAsync(token, database, signIn, timeProvider, cancellationToken);
        if (invitation is null || member is null)
        {
            return ProblemResponses.NotFound(LinkMessage);
        }

        var company = await database.CompanySettings.AsNoTracking().Select(settings => settings.Name).SingleAsync(cancellationToken);
        return Results.Ok(new InvitationResponse(member.Name, member.Email, company, signIn.MinimumPasswordLength));
    }

    /// <summary>
    /// AC-4 and AC-5: the person chooses a password for the invited email; the link stops working and they are
    /// signed in, like REQ-PLAT-003 sign-in.
    /// </summary>
    private static async Task<IResult> AcceptAsync(
        string token,
        AcceptInvitationRequest request,
        KeystoneDbContext database,
        SignInService signIn,
        AuditLog audit,
        TimeProvider timeProvider,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var (link, invitation, member) = await FindAsync(token, database, signIn, timeProvider, cancellationToken);
        if (link is null || invitation is null || member is null)
        {
            return ProblemResponses.NotFound(LinkMessage);
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < signIn.MinimumPasswordLength)
        {
            return ProblemResponses.Validation("password", PasswordMessage(signIn.MinimumPasswordLength));
        }

        var sessionId = signIn.AcceptInvitation(link, member, request.Password);
        invitation.Status = InvitationStatus.Accepted;
        invitation.AcceptedAt = timeProvider.GetUtcNow();
        audit.Add("invitation.accepted", "member", member.Id, null, new { member.Email });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // The email got a login some other way meanwhile (AC-8): this link can't be used.
            return ProblemResponses.NotFound(LinkMessage);
        }

        var principal = AuthenticationSetup.PrincipalFor(sessionId);
        await context.SignInAsync(SessionCookie.Scheme, principal, new AuthenticationProperties { IsPersistent = false });
        context.User = principal;
        AuthenticationSetup.IssueAntiforgeryTokens(context);
        return Results.NoContent();
    }

    /// <summary>
    /// The link, its invitation and the member, only while the link can still be used: pending, not expired, the
    /// member active and not removed from the company.
    /// </summary>
    private static async Task<(InvitationLink? Link, Invitation? Invitation, Member? Member)> FindAsync(
        string token, KeystoneDbContext database, SignInService signIn, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var link = await signIn.OpenInvitationLinkAsync(token, cancellationToken);
        if (link is null)
        {
            return (null, null, null);
        }

        var invitation = await database.Invitations.SingleOrDefaultAsync(row => row.Id == link.InvitationId, cancellationToken);
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == link.MemberId, cancellationToken);
        var usable = invitation is not null && member is not null && member.IsActive && member.LeftDate is null
            && InvitationRules.IsUsable(invitation.Status, invitation.ExpiresAt, timeProvider.GetUtcNow());
        return usable ? (link, invitation, member) : (null, null, null);
    }
}