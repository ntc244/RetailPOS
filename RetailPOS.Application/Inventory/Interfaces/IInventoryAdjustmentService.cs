using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public interface IInventoryAdjustmentService
{
    Task<InventoryAdjustmentResult> AdjustAsync(
        string storeCode,
        int userId,
        AdjustInventoryRequestDto request,
        CancellationToken cancellationToken = default);
}