using App.Infrastructure.Tenancy;

namespace App.Api.Platform.Tenancy;

/// <summary>
/// The company and member of the current request. Filled only by the session check (or by sign-in itself) from the
/// server-side login, never from anything the client sends (REQ-PLAT-003 AC-6).
/// </summary>
public sealed class RequestTenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public Guid? ActingMemberId { get; private set; }

    public void Set(Guid tenantId, Guid memberId)
    {
        TenantId = tenantId;
        ActingMemberId = memberId;
    }

    /// <summary>The signed-in member, for handlers behind a permission check (which guarantees one).</summary>
    public (Guid TenantId, Guid MemberId) Required =>
        TenantId is { } tenant && ActingMemberId is { } member
            ? (tenant, member)
            : throw new InvalidOperationException("No signed-in member for this request.");
}