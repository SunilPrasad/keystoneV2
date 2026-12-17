using System.Net;
using System.Net.Mail;

using Microsoft.Extensions.Options;

namespace App.Api.Platform.Email;

/// <summary>One email: a plain-text body and the same in HTML.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

/// <summary>Sends email. One interface, so the provider can change and tests can use a fake.</summary>
public interface IEmailSender
{
    /// <summary>Throws <see cref="EmailNotSentException"/> when the email could not be sent.</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>The email was not sent: email isn't set up, or the mail server refused it.</summary>
public sealed class EmailNotSentException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Sends through an SMTP server (Gmail for now) with TLS. Never logs the message, which may hold a link.</summary>
public sealed partial class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            throw new EmailNotSentException("Email isn't set up: Email:Username and Email:Password are missing.");
        }

        using var mail = new MailMessage
        {
            From = new MailAddress(_options.FromAddress ?? _options.Username!, _options.FromName),
            Subject = message.Subject,
            Body = message.TextBody,
        };
        mail.To.Add(message.To);
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, null, "text/html"));

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = true,
            Credentials = new NetworkCredential(_options.Username, _options.Password),
        };
        try
        {
            await client.SendMailAsync(mail, cancellationToken);
        }
        catch (SmtpException exception)
        {
            LogRefused(logger, exception, exception.StatusCode);
            throw new EmailNotSentException("The mail server refused the email.", exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The mail server refused an email ({Status}).")]
    private static partial void LogRefused(ILogger logger, Exception exception, SmtpStatusCode status);
}

public static class EmailSetup
{
    public static IServiceCollection AddKeystoneEmail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.Section));
        services.Configure<WebAppOptions>(configuration.GetSection(WebAppOptions.Section));
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<ChannelEmailQueue>();
        services.AddSingleton<IEmailQueue>(provider => provider.GetRequiredService<ChannelEmailQueue>());
        services.AddHostedService<EmailQueueWorker>();
        return services;
    }
}