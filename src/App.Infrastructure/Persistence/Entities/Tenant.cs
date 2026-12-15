using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>A customer company. Shared table: created by the platform, read-only to the application.</summary>
public sealed class Tenant
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public TenantStatus Status { get; set; }

    /// <summary>IANA time zone used for business dates, for example Asia/Kolkata.</summary>
    public required string TimeZone { get; set; }

    /// <summary>Month the financial year starts, 1 to 12 (4 = April).</summary>
    public int FinancialYearStartMonth { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}