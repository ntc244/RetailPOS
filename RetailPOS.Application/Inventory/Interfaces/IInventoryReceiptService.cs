
using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public enum ReceiptStockStatus
{
    Created,
    AlreadyProcessed,
    InvalidRequest,
    StoreNotFound,
    ProductNotAvailable,
    Forbidden,
    Conflict
}

public sealed record ReceiptStockResult(
    ReceiptStockStatus Status,
    ReceiptStockResponseDto? Receipt = null,
    int? ExistingMovementId = null,
    string? Message = null
);

public interface IInventoryReceiptService
{
    Task<ReceiptStockResult> ReceiveAsync(
        string storeCode,
        int userId,
        ReceiptStockRequestDto request,
        CancellationToken cancellationToken = default);
}
