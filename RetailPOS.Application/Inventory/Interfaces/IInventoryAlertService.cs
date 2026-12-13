using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public interface IInventoryAlertService
{
    Task<(bool Ok, string ErrorCode, string? Message, InventoryAlertsResponseDto? Data)> GetAlertsAsync(
        string storeCode,
        int userId,
        decimal? threshold = null,
        string? status = null,
        CancellationToken cancellationToken = default);
}