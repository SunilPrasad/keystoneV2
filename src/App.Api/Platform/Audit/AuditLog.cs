using System.Text.Json;

using App.Infrastructure.Persistence;
using App.Infrastructure.Persistence.Entities;

namespace App.Api.Platform.Audit;

/// <summary>Adds an audit entry to the same save as the change it records, so both happen or neither does.</summary>
public sealed class AuditLog(KeystoneDbContext database)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Add(string action, string entityType, Guid? entityId, object? before, object? after) =>
        database.AuditLog.Add(new AuditEntry
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Before = before is null ? null : JsonSerializer.Serialize(before, Json),
            After = after is null ? null : JsonSerializer.Serialize(after, Json),
        });
}