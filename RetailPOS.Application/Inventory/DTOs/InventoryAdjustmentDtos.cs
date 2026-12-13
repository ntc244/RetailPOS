namespace RetailPOS.Application.Inventory.DTOs;

public sealed class AdjustInventoryRequestDto
{
    public int ProductId { get; set; }

    public string AdjustmentType { get; set; } = string.Empty;

    public decimal QuantityChange { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string AdjustmentRequestId { get; set; } = string.Empty;
}

public enum InventoryAdjustmentStatus
{
    Created,
    AlreadyProcessed,
    InvalidRequest,
    StoreNotFound,
    ProductNotAvailable,
    InsufficientStock,
    Forbidden,
    Conflict
}

public sealed class AdjustInventoryResponseDto
{
    public int InventoryBalanceId { get; set; }

    public int StockMovementId { get; set; }

    public string StoreCode { get; set; } = string.Empty;

    public int ProductId { get; set; }

    public string AdjustmentType { get; set; } = string.Empty;

    public decimal PreviousQuantity { get; set; }

    public decimal QuantityChange { get; set; }

    public decimal NewQuantity { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string AdjustmentRequestId { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed record InventoryAdjustmentResult(
    InventoryAdjustmentStatus Status,
    AdjustInventoryResponseDto? Adjustment = null,
    int? ExistingMovementId = null,
    string? Message = null);