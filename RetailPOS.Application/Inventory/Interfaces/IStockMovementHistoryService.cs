using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public interface IStockMovementHistoryService
{
    Task<(bool Ok, string ErrorCode, string? Message, StockMovementHistoryResponseDto? Data)> GetHistoryAsync(
        string storeCode,
        int userId,
        StockMovementHistoryQueryDto query,
        CancellationToken cancellationToken = default);
}