namespace App.Api.Platform.Authentication;

/// <summary>Product-wide sign-in security settings (REQ-PLAT-003), from the "SignIn" configuration section.</summary>
public sealed class SignInOptions
{
    public const string Section = "SignIn";

    /// <summary>AC-3: wrong passwords in a row before the login is locked.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>AC-3: how long a locked login stays locked.</summary>
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>AC-4: a session ends after this long without activity.</summary>
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromHours(8);

    /// <summary>AC-8: the shortest password accepted.</summary>
    public int MinimumPasswordLength { get; set; } = 10;
}