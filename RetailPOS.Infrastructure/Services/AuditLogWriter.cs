using System.Diagnostics;
using System.Text.Json;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class AuditLogWriter : IAuditLogWriter
{
    private readonly RetailPosDbContext _db;

    public AuditLogWriter(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task WriteAsync(
        int? storeId,
        int? actorUserId,
        string actionCode,
        string entityType,
        string entityId,
        string outcome,
        object? details = null,
        CancellationToken cancellationToken = default)
    {
        string detailsJson = details is null
            ? "{}"
            : JsonSerializer.Serialize(details);

        string requestId = Activity.Current?.Id ?? Guid.NewGuid().ToString("N");

        _db.AuditLogs.Add(new AuditLog
        {
            StoreId = storeId,
            ActorUserId = actorUserId,
            ActionCode = actionCode,
            EntityType = entityType,
            EntityId = entityId,
            Outcome = outcome,
            DetailsJson = detailsJson,
            RequestId = requestId,
            OccurredAt = DateTimeOffset.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);
    }
}