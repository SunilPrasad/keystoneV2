namespace App.Infrastructure.Tenancy;

/// <summary>
/// The company and member a unit of work acts for. Resolved by the API from the verified token plus the
/// members table, never from the request body or URL. Background jobs set it explicitly, one company at a time.
/// </summary>
public interface ITenantContext
{
    /// <summary>The current company, or null when none is set (then every company-owned query returns nothing).</summary>
    Guid? TenantId { get; }

    /// <summary>The member doing the work, stamped into created_by and deleted_by. Null means the system.</summary>
    Guid? ActingMemberId { get; }
}