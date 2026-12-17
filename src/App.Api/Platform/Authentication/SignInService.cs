using System.Security.Cryptography;
using System.Text.Json;

using App.Api.Platform.Tenancy;
using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace App.Api.Platform.Authentication;

public enum SignInOutcome
{
    SignedIn,
    Incorrect,
    Locked,

    /// <summary>REQ-SETUP-005 AC-7: the password is right but the member has been made inactive.</summary>
    Inactive,
}

public sealed record SignInResult(SignInOutcome Outcome, Guid? SessionId = null);

/// <summary>
/// The only code that reads or writes the sign-in directory (logins, login_sessions, invitation_links,
/// password_reset_links): REQ-PLAT-003, REQ-SETUP-005, REQ-SETUP-006. Password resets are in SignInService.PasswordReset. Those tables have no company policy, so every query here is by one email, one session, one link or
/// the current company, never across companies.
/// </summary>
public sealed partial class SignInService(
    KeystoneDbContext database,
    RequestTenantContext tenantContext,
    IPasswordHasher<Login> passwordHasher,
    IOptions<SignInOptions> options,
    TimeProvider timeProvider)
{
    // Verifying against this when the email is unknown takes as long as a real check (AC-2: no hint either way).
    private static readonly Lazy<string> UnknownEmailHash = new(() =>
        new PasswordHasher<Login>().HashPassword(new Login { Email = "", NormalizedEmail = "", PasswordHash = "" }, Guid.NewGuid().ToString()));

    private readonly SignInOptions _options = options.Value;

    public static string Normalise(string email) => email.Trim().ToLowerInvariant();

    public async Task<SignInResult> SignInAsync(string email, string password, CancellationToken cancellationToken)
    {
        var normalizedEmail = Normalise(email);
        var login = await database.Logins.SingleOrDefaultAsync(row => row.NormalizedEmail == normalizedEmail, cancellationToken);
        if (login is null)
        {
            passwordHasher.VerifyHashedPassword(new Login { Email = "", NormalizedEmail = "", PasswordHash = "" }, UnknownEmailHash.Value, password);
            return new SignInResult(SignInOutcome.Incorrect);
        }

        var now = timeProvider.GetUtcNow();
        if (login.LockedUntil > now)
        {
            return new SignInResult(SignInOutcome.Locked);
        }

        // From here the company is known: audit entries and the member belong to it.
        tenantContext.Set(login.TenantId, login.MemberId);
        var verification = passwordHasher.VerifyHashedPassword(login, login.PasswordHash, password);
        var member = verification == PasswordVerificationResult.Failed
            ? null
            : await database.Members.SingleOrDefaultAsync(row => row.Id == login.MemberId, cancellationToken);

        if (member is null)
        {
            return await RecordFailureAsync(login, now, cancellationToken);
        }

        // REQ-SETUP-005 AC-7: said only after the right password, so it gives nothing away to a stranger.
        if (!member.IsActive)
        {
            login.FailedCount = 0;
            AddAudit("login.refused_inactive", login);
            await database.SaveChangesAsync(cancellationToken);
            return new SignInResult(SignInOutcome.Inactive);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            login.PasswordHash = passwordHasher.HashPassword(login, password);
        }

        login.FailedCount = 0;
        login.LockedUntil = null;
        member.LastLoginAt = now;
        var session = new LoginSession { Id = Guid.NewGuid(), LoginId = login.Id, CreatedAt = now, LastSeenAt = now };
        database.LoginSessions.Add(session);
        AddAudit("login.signed_in", login);
        await database.SaveChangesAsync(cancellationToken);

        return new SignInResult(SignInOutcome.SignedIn, session.Id);
    }

    /// <summary>
    /// AC-4 and AC-6: the member behind a session cookie, or null when the session has ended or been idle too long.
    /// Sets the request's company and member when valid.
    /// </summary>
    public async Task<bool> ValidateSessionAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var row = await database.LoginSessions
            .Where(session => session.Id == sessionId && session.EndedAt == null)
            .Join(database.Logins, session => session.LoginId, login => login.Id, (session, login) => new { session, login.TenantId, login.MemberId })
            .SingleOrDefaultAsync(cancellationToken);
        if (row is null)
        {
            return false;
        }

        if (now - row.session.LastSeenAt > _options.IdleTimeout)
        {
            row.session.EndedAt = now;
            await database.SaveChangesAsync(cancellationToken);
            return false;
        }

        tenantContext.Set(row.TenantId, row.MemberId);
        // REQ-SETUP-005 AC-7: an inactive member's sessions stop working on their next request.
        if (!await database.Members.AnyAsync(member => member.Id == row.MemberId && member.IsActive, cancellationToken))
        {
            return false;
        }

        // Activity extends the session; written at most once a minute to keep requests cheap.
        if (now - row.session.LastSeenAt > TimeSpan.FromMinutes(1))
        {
            row.session.LastSeenAt = now;
            await database.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    /// <summary>AC-5: ends the session at once, so the cookie no longer works anywhere.</summary>
    public async Task SignOutAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        var session = await database.LoginSessions.SingleOrDefaultAsync(row => row.Id == sessionId && row.EndedAt == null, cancellationToken);
        if (session is null)
        {
            return;
        }

        var login = await database.Logins.SingleAsync(row => row.Id == session.LoginId, cancellationToken);
        session.EndedAt = timeProvider.GetUtcNow();
        AddAudit("login.signed_out", login);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>REQ-SETUP-005 AC-7: ends every session of a member of the current company. The caller saves.</summary>
    public async Task EndSessionsAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.Required.TenantId;
        var now = timeProvider.GetUtcNow();
        var sessions = await database.LoginSessions
            .Where(session => session.EndedAt == null)
            .Join(
                database.Logins.Where(login => login.TenantId == tenantId && login.MemberId == memberId),
                session => session.LoginId,
                login => login.Id,
                (session, _) => session)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.EndedAt = now;
        }
    }

    /// <summary>The members of the current company who have a login (REQ-SETUP-005: they have joined).</summary>
    public async Task<HashSet<Guid>> MembersWithLoginAsync(CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.Required.TenantId;
        return [.. await database.Logins.Where(login => login.TenantId == tenantId).Select(login => login.MemberId).ToListAsync(cancellationToken)];
    }

    /// <summary>
    /// REQ-SETUP-005 AC-8: one email belongs to one company. True when another company has a login for this email,
    /// or a link for it that still works. Never says which company.
    /// </summary>
    public async Task<bool> EmailUsedElsewhereAsync(string email, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.Required.TenantId;
        var normalizedEmail = Normalise(email);
        var now = timeProvider.GetUtcNow();
        return await database.Logins.AnyAsync(login => login.NormalizedEmail == normalizedEmail && login.TenantId != tenantId, cancellationToken)
            || await database.InvitationLinks.AnyAsync(
                link => link.NormalizedEmail == normalizedEmail && link.TenantId != tenantId && link.ExpiresAt > now, cancellationToken);
    }

    /// <summary>
    /// REQ-SETUP-005 AC-2: a new secret link for an invitation of the current company. Returns the token for the
    /// email and its hash for the invitation row; only the hash is stored. The caller saves.
    /// </summary>
    public (string Token, string TokenHash) AddInvitationLink(Guid invitationId, Guid memberId, string email, DateTimeOffset expiresAt)
    {
        var token = NewToken();
        var tokenHash = HashToken(token);
        database.InvitationLinks.Add(new InvitationLink
        {
            TokenHash = tokenHash,
            TenantId = tenantContext.Required.TenantId,
            InvitationId = invitationId,
            MemberId = memberId,
            NormalizedEmail = Normalise(email),
            ExpiresAt = expiresAt,
        });
        return (token, tokenHash);
    }

    /// <summary>AC-5: the links of these invitations of the current company stop working. The caller saves.</summary>
    public async Task RemoveInvitationLinksAsync(IReadOnlyCollection<Guid> invitationIds, CancellationToken cancellationToken)
    {
        var tenantId = tenantContext.Required.TenantId;
        database.InvitationLinks.RemoveRange(await database.InvitationLinks
            .Where(link => link.TenantId == tenantId && invitationIds.Contains(link.InvitationId))
            .ToListAsync(cancellationToken));
    }

    /// <summary>
    /// Opens a link from an invitation email before anyone is signed in. Finds its company through the sign-in
    /// directory and from then on acts as the invited member inside that company only. Null when the link is
    /// unknown, used or expired.
    /// </summary>
    public async Task<InvitationLink?> OpenInvitationLinkAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(token);
        var link = await database.InvitationLinks.SingleOrDefaultAsync(row => row.TokenHash == tokenHash, cancellationToken);
        if (link is null || link.ExpiresAt <= timeProvider.GetUtcNow())
        {
            return null;
        }

        tenantContext.Set(link.TenantId, link.MemberId);
        return link;
    }

    /// <summary>
    /// AC-4 and AC-5: the invited member chooses a password, which creates their login; the link stops working and
    /// they are signed in. The caller saves (a clash on the email is the unique index on logins).
    /// </summary>
    public Guid AcceptInvitation(InvitationLink link, Member member, string password)
    {
        var now = timeProvider.GetUtcNow();
        var login = new Login
        {
            Id = Guid.NewGuid(),
            Email = member.Email,
            NormalizedEmail = Normalise(member.Email),
            PasswordHash = "",
            TenantId = link.TenantId,
            MemberId = member.Id,
            CreatedAt = now,
        };
        login.PasswordHash = passwordHasher.HashPassword(login, password);
        database.Logins.Add(login);
        database.InvitationLinks.Remove(link);
        member.LastLoginAt = now;
        var session = new LoginSession { Id = Guid.NewGuid(), LoginId = login.Id, CreatedAt = now, LastSeenAt = now };
        database.LoginSessions.Add(session);
        return session.Id;
    }

    /// <summary>The shortest password accepted (REQ-PLAT-003 AC-8, REQ-SETUP-005 AC-4).</summary>
    public int MinimumPasswordLength => _options.MinimumPasswordLength;

    /// <summary>A new secret for a link: 32 random bytes, URL-safe.</summary>
    private static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string HashToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token)));

    public string HashPassword(string password) =>
        passwordHasher.HashPassword(new Login { Email = "", NormalizedEmail = "", PasswordHash = "" }, password);

    private async Task<SignInResult> RecordFailureAsync(Login login, DateTimeOffset now, CancellationToken cancellationToken)
    {
        login.FailedCount++;
        var locked = login.FailedCount >= _options.MaxFailedAttempts;
        if (locked)
        {
            login.FailedCount = 0;
            login.LockedUntil = now + _options.LockoutDuration;
            AddAudit("login.locked", login);
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SignInResult(locked ? SignInOutcome.Locked : SignInOutcome.Incorrect);
    }

    // AC-10. Never includes the password; the email is the member's own work email already held by the company.
    private void AddAudit(string action, Login login) =>
        database.AuditLog.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = "member",
            EntityId = login.MemberId,
            After = JsonSerializer.Serialize(new { email = login.Email }),
        });
}