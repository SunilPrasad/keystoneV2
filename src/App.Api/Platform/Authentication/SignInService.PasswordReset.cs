using System.Text.Json;

using App.Infrastructure.Persistence.Entities;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace App.Api.Platform.Authentication;

/// <summary>Who to email a reset link to, and the link's secret. Only for an active member who signs in with a password.</summary>
public sealed record PasswordResetEmail(string Email, string Name, string Token, DateTimeOffset ExpiresAt);

public enum PasswordResetOutcome
{
    Reset,
    LinkNotValid,
    TooShort,
    SameAsCurrent,
}

/// <summary>A completed reset: the new session, and who to tell (AC-7).</summary>
public sealed record PasswordResetResult(PasswordResetOutcome Outcome, Guid? SessionId = null, string? Email = null, string? Name = null);

// REQ-SETUP-006 Forgot password and REQ-SETUP-007 sign out everywhere after a reset.
public sealed partial class SignInService
{
    /// <summary>
    /// AC-1, AC-2, AC-4, AC-6: a new reset link for an active member, replacing any earlier one. Null when nothing is
    /// to be sent: unknown email, inactive member or too many requests. The caller answers the same either way.
    /// </summary>
    public async Task<PasswordResetEmail?> RequestPasswordResetAsync(string email, CancellationToken cancellationToken)
    {
        var normalizedEmail = Normalise(email);
        var login = await database.Logins.SingleOrDefaultAsync(row => row.NormalizedEmail == normalizedEmail, cancellationToken);
        if (login is null)
        {
            return null;
        }

        // From here the company is known: the member and the audit entry belong to it (AC-8).
        tenantContext.Set(login.TenantId, login.MemberId);
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == login.MemberId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var sinceHourAgo = now - TimeSpan.FromHours(1);
        var recent = await database.PasswordResetLinks
            .CountAsync(link => link.LoginId == login.Id && link.CreatedAt > sinceHourAgo, cancellationToken);
        var refusal = member is null || !member.IsActive ? "inactive"
            : recent >= _options.MaxPasswordResetsPerHour ? "too_many_requests"
            : null;
        if (refusal is not null)
        {
            AddAudit("password_reset.refused", login, new { email = login.Email, reason = refusal });
            await database.SaveChangesAsync(cancellationToken);
            return null;
        }

        await EndOpenResetLinksAsync(login.Id, now, cancellationToken);
        var token = NewToken();
        var expiresAt = now + _options.PasswordResetLifetime;
        database.PasswordResetLinks.Add(new PasswordResetLink
        {
            TokenHash = HashToken(token),
            LoginId = login.Id,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        });
        AddAudit("password_reset.requested", login, new { email = login.Email, expiresAt });
        await database.SaveChangesAsync(cancellationToken);
        return new PasswordResetEmail(login.Email, member!.Name, token, expiresAt);
    }

    /// <summary>The email a reset link is for, while the link still works (AC-3); null otherwise.</summary>
    public async Task<string?> OpenPasswordResetAsync(string token, CancellationToken cancellationToken) =>
        (await FindResetAsync(token, cancellationToken))?.Login.Email;

    /// <summary>
    /// AC-3, AC-5, REQ-SETUP-007 AC-1: sets the new password, ends the link and every session of the login, and signs
    /// the member in afresh here.
    /// </summary>
    public async Task<PasswordResetResult> ResetPasswordAsync(string token, string password, CancellationToken cancellationToken)
    {
        var found = await FindResetAsync(token, cancellationToken);
        if (found is null)
        {
            return new PasswordResetResult(PasswordResetOutcome.LinkNotValid);
        }

        var (link, login, member) = found.Value;
        if (password.Length < _options.MinimumPasswordLength)
        {
            return new PasswordResetResult(PasswordResetOutcome.TooShort);
        }

        if (passwordHasher.VerifyHashedPassword(login, login.PasswordHash, password) != PasswordVerificationResult.Failed)
        {
            return new PasswordResetResult(PasswordResetOutcome.SameAsCurrent);
        }

        var now = timeProvider.GetUtcNow();
        login.PasswordHash = passwordHasher.HashPassword(login, password);
        login.FailedCount = 0;
        login.LockedUntil = null;
        link.EndedAt = now;

        // REQ-SETUP-007: anyone who knew the old password loses access at once.
        var sessions = await database.LoginSessions
            .Where(session => session.LoginId == login.Id && session.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var session in sessions)
        {
            session.EndedAt = now;
        }

        var fresh = new LoginSession { Id = Guid.NewGuid(), LoginId = login.Id, CreatedAt = now, LastSeenAt = now };
        database.LoginSessions.Add(fresh);
        member.LastLoginAt = now;
        AddAudit("password_reset.completed", login, new { email = login.Email, sessionsEnded = sessions.Count });
        await database.SaveChangesAsync(cancellationToken);
        return new PasswordResetResult(PasswordResetOutcome.Reset, fresh.Id, login.Email, member.Name);
    }

    /// <summary>The link, its login and member, only while it works and the member is active. Sets the company.</summary>
    private async Task<(PasswordResetLink Link, Login Login, Member Member)?> FindResetAsync(string token, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(token);
        var now = timeProvider.GetUtcNow();
        var link = await database.PasswordResetLinks
            .SingleOrDefaultAsync(row => row.TokenHash == tokenHash && row.EndedAt == null && row.ExpiresAt > now, cancellationToken);
        if (link is null)
        {
            return null;
        }

        var login = await database.Logins.SingleAsync(row => row.Id == link.LoginId, cancellationToken);
        tenantContext.Set(login.TenantId, login.MemberId);
        var member = await database.Members.SingleOrDefaultAsync(row => row.Id == login.MemberId, cancellationToken);
        return member is { IsActive: true } ? (link, login, member) : null;
    }

    /// <summary>AC-4: earlier links stop working when a new one is sent. The caller saves.</summary>
    private async Task EndOpenResetLinksAsync(Guid loginId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var open = await database.PasswordResetLinks
            .Where(link => link.LoginId == loginId && link.EndedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var link in open)
        {
            link.EndedAt = now;
        }
    }

    private void AddAudit(string action, Login login, object after) =>
        database.AuditLog.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = "member",
            EntityId = login.MemberId,
            After = JsonSerializer.Serialize(after, AuditJson),
        });

    private static readonly JsonSerializerOptions AuditJson = new(JsonSerializerDefaults.Web);
}