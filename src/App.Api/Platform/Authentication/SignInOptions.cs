namespace App.Api.Platform.Authentication;

/// <summary>Product-wide sign-in security settings (REQ-PLAT-003), from the "SignIn" configuration section.</summary>
public sealed class SignInOptions
{
    public const string Section = "SignIn";

    /// <summary>AC-3: wrong passwords in a row before the login is locked.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>AC-3: how long a locked login stays locked.</summary>
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// AC-4: a session ends after this long without activity, so a member who uses Keystone within a week stays
    /// signed in, also after closing the browser. Signing out, a password reset or being made inactive still ends it.
    /// </summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromDays(7);

    /// <summary>AC-8: the shortest password accepted.</summary>
    public int MinimumPasswordLength { get; set; } = 10;

    /// <summary>REQ-SETUP-006 AC-3: how long a reset link works.</summary>
    public TimeSpan PasswordResetLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>REQ-SETUP-006 AC-6: reset requests per email in any hour; more send nothing.</summary>
    public int MaxPasswordResetsPerHour { get; set; } = 3;
}