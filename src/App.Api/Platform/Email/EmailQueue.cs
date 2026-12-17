using System.Threading.Channels;

namespace App.Api.Platform.Email;

/// <summary>
/// Sends email after the request has answered (REQ-SETUP-006). Used where the answer must not depend on whether an
/// email went out, so the time taken can't give away who has an account. Invitations send directly instead, because
/// the Admin needs to know if sending failed.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}

public sealed class ChannelEmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message) => _channel.Writer.TryWrite(message);
}

/// <summary>Sends queued email one at a time. A failure is logged (never the message, which may hold a link).</summary>
public sealed partial class EmailQueueWorker(ChannelEmailQueue queue, IServiceScopeFactory scopes, ILogger<EmailQueueWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IEmailSender>().SendAsync(message, stoppingToken);
            }
            catch (EmailNotSentException exception)
            {
                LogNotSent(logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "A queued email was not sent.")]
    private static partial void LogNotSent(ILogger logger, Exception exception);
}