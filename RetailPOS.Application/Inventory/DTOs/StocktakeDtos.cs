namespace RetailPOS.Application.Inventory.DTOs;

public sealed class CreateStocktakeRequestDto
{
    public string? Notes { get; set; }

    public IReadOnlyList<int>? ProductIds { get; set; }
}

public sealed class RecordStocktakeCountItemDto
{
    public int ProductId { get; set; }

    public decimal CountedQuantity { get; set; }

    public string? Note { get; set; }
}

public sealed class RecordStocktakeCountsRequestDto
{
    public IReadOnlyList<RecordStocktakeCountItemDto> Items { get; set; }
        = Array.Empty<RecordStocktakeCountItemDto>();
}

public sealed class ApproveStocktakeRequestDto
{
    public string? ApprovalNote { get; set; }
}

public sealed class StocktakeItemDto
{
    public int StocktakeItemId { get; set; }

    public int ProductId { get; set; }

    public string SKU { get; set; } = string.Empty;

    public string ProductName { get; set; } = string.Empty;

    public string UnitName { get; set; } = string.Empty;

    public decimal SystemQuantity { get; set; }

    public decimal? CountedQuantity { get; set; }

    public decimal? VarianceQuantity { get; set; }

    public string? Note { get; set; }
}

public sealed class StocktakeResponseDto
{
    public int StocktakeId { get; set; }

    public string StoreCode { get; set; } = string.Empty;

    public string StocktakeNumber { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string? Notes { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int? ApprovedByUserId { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public IReadOnlyList<StocktakeItemDto> Items { get; set; }
        = Array.Empty<StocktakeItemDto>();
}