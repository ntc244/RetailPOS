namespace RetailPOS.Application.Inventory.DTOs;

public sealed class InventoryAlertItemDto
{
    public int ProductId { get; init; }

    public string SKU { get; init; } = string.Empty;

    public string ProductName { get; init; } = string.Empty;

    public string? CategoryName { get; init; }

    public string UnitName { get; init; } = string.Empty;

    public decimal QuantityOnHand { get; init; }

    public decimal LowStockThreshold { get; init; }

    public decimal SuggestedReorderQuantity { get; init; }

    public string AlertStatus { get; init; } = string.Empty; // OUT_OF_STOCK | LOW_STOCK
}

public sealed class InventoryAlertsResponseDto
{
    public string StoreCode { get; init; } = string.Empty;

    public decimal LowStockThreshold { get; init; }

    public int TotalAlertCount { get; init; }

    public int OutOfStockCount { get; init; }

    public int LowStockCount { get; init; }

    public IReadOnlyList<InventoryAlertItemDto> Items { get; init; } = [];
}