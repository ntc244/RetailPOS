
namespace RetailPOS.Application.Inventory.DTOs;

public sealed class ReceiptStockResponseDto
{
    public int InventoryBalanceId { get; set; }

    public int StockMovementId { get; set; }

    public string StoreCode { get; set; }
        = string.Empty;

    public int ProductId { get; set; }

    public decimal PreviousQuantity { get; set; }

    public decimal ReceivedQuantity { get; set; }

    public decimal NewQuantity { get; set; }

    public string MovementRequestId { get; set; }
        = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}
