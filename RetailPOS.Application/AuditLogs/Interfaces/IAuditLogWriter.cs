namespace RetailPOS.Application.AuditLogs.Interfaces;

public interface IAuditLogWriter
{
    Task WriteAsync(
        int? storeId,
        int? actorUserId,
        string actionCode,
        string entityType,
        string entityId,
        string outcome,
        object? details = null,
        CancellationToken cancellationToken = default);
}