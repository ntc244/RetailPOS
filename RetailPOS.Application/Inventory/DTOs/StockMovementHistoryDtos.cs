namespace RetailPOS.Application.Inventory.DTOs;

public sealed class StockMovementHistoryQueryDto
{
    public int? ProductId { get; set; }

    public string? MovementType { get; set; }

    public int? PerformedByUserId { get; set; }

    public DateTimeOffset? FromDate { get; set; }

    public DateTimeOffset? ToDate { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}

public sealed class StockMovementHistoryItemDto
{
    public int StockMovementId { get; set; }

    public int InventoryBalanceId { get; set; }

    public string StoreCode { get; set; } = string.Empty;

    public int ProductId { get; set; }

    public string SKU { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string UnitName { get; set; } = string.Empty;

    public string MovementType { get; set; } = string.Empty;

    public decimal QuantityChange { get; set; }

    public string SourceType { get; set; } = string.Empty;

    public string? SourceId { get; set; }

    public string MovementRequestId { get; set; } = string.Empty;

    public string? Reason { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int? PerformedByUserId { get; set; }
}

public sealed class StockMovementHistoryResponseDto
{
    public int Page { get; set; }

    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public IReadOnlyList<StockMovementHistoryItemDto> Items { get; set; }
        = Array.Empty<StockMovementHistoryItemDto>();
}