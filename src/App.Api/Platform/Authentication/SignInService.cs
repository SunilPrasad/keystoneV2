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
}

public sealed record SignInResult(SignInOutcome Outcome, Guid? SessionId = null);

/// <summary>
/// The only code that reads or writes the sign-in directory (logins, login_sessions): REQ-PLAT-003. Those tables have
/// no company policy, so every query here is by one email or one session id, never a list.
/// </summary>
public sealed class SignInService(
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
        if (!await database.Members.AnyAsync(member => member.Id == row.MemberId, cancellationToken))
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