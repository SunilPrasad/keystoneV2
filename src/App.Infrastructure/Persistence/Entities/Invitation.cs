using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

public sealed class Invitation : TenantOwnedEntity
{
    public Guid Id { get; set; }

    public Guid MemberId { get; set; }

    public required string Email { get; set; }

    /// <summary>SHA-256 of the secret link, hex encoded. The link itself is never stored.</summary>
    public required string TokenHash { get; set; }

    public InvitationStatus Status { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? AcceptedAt { get; set; }
}