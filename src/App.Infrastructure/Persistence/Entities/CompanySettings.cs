namespace App.Infrastructure.Persistence.Entities;

/// <summary>The settings a company edits itself (REQ-SETUP-001). One row per company.</summary>
public sealed class CompanySettings : TenantOwnedEntity
{
    /// <summary>The name shown in the app.</summary>
    public required string Name { get; set; }

    /// <summary>IANA time zone used for business dates, for example Asia/Kolkata.</summary>
    public required string TimeZone { get; set; }

    /// <summary>Month the financial year starts, 1 to 12 (4 = April).</summary>
    public int FinancialYearStartMonth { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    /// <summary>The member who last changed the settings; null means the system.</summary>
    public Guid? UpdatedBy { get; set; }
}