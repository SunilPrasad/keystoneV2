using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

/// <summary>
/// A customer company: the platform's own record (status, billing later). Read-only to the application; the
/// settings a company edits itself live in <see cref="CompanySettings"/>.
/// </summary>
public sealed class Tenant
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public TenantStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}