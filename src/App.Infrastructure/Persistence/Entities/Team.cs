using App.Domain.Organisation;

namespace App.Infrastructure.Persistence.Entities;

public sealed class Team : TenantBusinessRecord
{
    public required string Name { get; set; }

    public TeamType TeamType { get; set; }

    /// <summary>When set, replaces the sum of the pod targets.</summary>
    public decimal? TargetOverride { get; set; }
}