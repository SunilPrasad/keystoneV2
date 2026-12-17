namespace App.Api.Platform.Email;

/// <summary>
/// How Keystone sends email (REQ-SETUP-005, decided on #13: any SMTP server, such as Gmail or Brevo). Username and
/// Password are secrets: set them with user secrets locally or the host's secret store, never in a config file.
/// </summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    public string Host { get; set; } = "smtp.gmail.com";

    public int Port { get; set; } = 587;

    /// <summary>The SMTP login.</summary>
    public string? Username { get; set; }

    /// <summary>The SMTP password or key. For Gmail, an app password, not the account password.</summary>
    public string? Password { get; set; }

    /// <summary>The From address, when it differs from the login (Brevo: a sender verified in Brevo).</summary>
    public string? FromAddress { get; set; }

    public string FromName { get; set; } = "Keystone";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);
}

/// <summary>Where the web app lives, for links in emails. For example https://app.example.com.</summary>
public sealed class WebAppOptions
{
    public const string Section = "WebApp";

    public string? PublicUrl { get; set; }
}