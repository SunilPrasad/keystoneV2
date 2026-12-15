namespace App.Infrastructure.Tenancy;

/// <summary>A tenant context with fixed values, for background jobs, tools and tests.</summary>
public sealed record FixedTenantContext(Guid? TenantId, Guid? ActingMemberId = null) : ITenantContext
{
    public static FixedTenantContext None { get; } = new(TenantId: null);
}