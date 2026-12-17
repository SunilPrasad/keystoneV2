using System.Collections.Concurrent;
using System.Text.RegularExpressions;

using App.Api.Platform.Email;

namespace App.Api.Tests.Api;

/// <summary>Keeps emails instead of sending them (REQ-SETUP-005: tests never use the real account).</summary>
public sealed partial class FakeEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    /// <summary>When true, every send fails as if the mail server refused it.</summary>
    public bool Fail { get; set; }

    public IReadOnlyList<EmailMessage> Sent => [.. _sent];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fail)
        {
            throw new EmailNotSentException("Refused by the test.");
        }

        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>The secret from the newest invitation or reset link sent to this address.</summary>
    public string LastTokenFor(string email) =>
        Link().Match(_sent.Last(message => message.To == email && Link().IsMatch(message.TextBody)).TextBody).Groups["token"].Value;

    public int CountTo(string email, string subject) => _sent.Count(message => message.To == email && message.Subject == subject);

    [GeneratedRegex("/(invitation|reset-password)/(?<token>[A-Za-z0-9_-]+)")]
    private static partial Regex Link();
}
/// <summary>The queue in tests: sends at once through the fake sender, so tests can see the email.</summary>
public sealed class ImmediateEmailQueue(FakeEmailSender sender) : IEmailQueue
{
    public void Enqueue(EmailMessage message) => sender.SendAsync(message, CancellationToken.None).GetAwaiter().GetResult();
}