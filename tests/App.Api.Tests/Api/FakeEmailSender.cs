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

    /// <summary>The secret from the newest invitation link sent to this address.</summary>
    public string LastTokenFor(string email) =>
        InvitationLink().Match(_sent.Last(message => message.To == email).TextBody).Groups["token"].Value;

    [GeneratedRegex("/invitation/(?<token>[A-Za-z0-9_-]+)")]
    private static partial Regex InvitationLink();
}