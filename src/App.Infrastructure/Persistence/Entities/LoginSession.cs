namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// One signed-in browser session (REQ-PLAT-003 AC-4, AC-5). The cookie carries only its id; ending the session
/// here makes the cookie useless at once. Platform table, like <see cref="Login"/>.
/// </summary>
public sealed class LoginSession
{
    public Guid Id { get; set; }

    public Guid LoginId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset? EndedAt { get; set; }
}