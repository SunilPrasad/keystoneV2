namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A person's sign-in identity (REQ-PLAT-003): the sign-in directory. Platform table, not company-owned, because
/// sign-in must find the email before the company is known. Holds no names, pay or other company data.
/// </summary>
public sealed class Login
{
    public Guid Id { get; set; }

    public required string Email { get; set; }

    /// <summary>The email trimmed and in lower case; unique across all companies (one email, one company).</summary>
    public required string NormalizedEmail { get; set; }

    /// <summary>A salted hash from ASP.NET Core Identity's password hasher. Never the password itself.</summary>
    public required string PasswordHash { get; set; }

    /// <summary>Wrong passwords in a row since the last successful sign-in.</summary>
    public int FailedCount { get; set; }

    public DateTimeOffset? LockedUntil { get; set; }

    public Guid TenantId { get; set; }

    public Guid MemberId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}