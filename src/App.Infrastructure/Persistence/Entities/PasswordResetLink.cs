namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One "forgot password" link (REQ-SETUP-006). Platform table in the sign-in directory, like <see cref="Login"/>:
/// opened before anyone is signed in, read only by the sign-in service, one hash or one login at a time. Rows stay
/// after use, so requests can be counted per hour (AC-6).
/// </summary>
public sealed class PasswordResetLink
{
    /// <summary>SHA-256 of the secret link, hex encoded. The link itself is never stored.</summary>
    public required string TokenHash { get; set; }

    public Guid LoginId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>Set when the link was used, or replaced by a newer one (AC-3, AC-4). A link works only while null.</summary>
    public DateTimeOffset? EndedAt { get; set; }
}