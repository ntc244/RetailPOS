using RetailPOS.Application.AuditLogs.DTOs;

namespace RetailPOS.Application.AuditLogs.Interfaces;

public interface IAuditLogQueryService
{
    Task<(bool Ok, string ErrorCode, string? Message, AuditLogPagedResultDto? Data)> GetStoreAuditLogsAsync(
        string storeCode,
        int actingUserId,
        AuditLogQueryRequestDto query,
        CancellationToken cancellationToken = default);
}