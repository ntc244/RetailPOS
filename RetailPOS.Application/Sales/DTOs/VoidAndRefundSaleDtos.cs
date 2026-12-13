namespace RetailPOS.Application.Sales.DTOs;

public sealed class VoidSaleRequestDto
{
    public string? Reason { get; set; }
}

public sealed class VoidSaleResponseDto
{
    public int SaleId { get; set; }

    public string SaleNumber { get; set; } = string.Empty;

    public string StoreCode { get; set; } = string.Empty;

    public string SaleStatus { get; set; } = string.Empty;

    public string? VoidReason { get; set; }

    public DateTimeOffset? VoidedAt { get; set; }

    public int? VoidedByUserId { get; set; }

    public decimal RestockedTotalQuantity { get; set; }
}

public sealed class RefundSaleItemRequestDto
{
    public int SaleItemId { get; set; }

    public decimal Quantity { get; set; }
}

public sealed class RefundSaleRequestDto
{
    public Guid? RefundRequestId { get; set; }

    public string? Reason { get; set; }

    public List<RefundSaleItemRequestDto> Items { get; set; } = [];
}

public sealed class RefundSaleResponseDto
{
    public int SaleId { get; set; }

    public string SaleNumber { get; set; } = string.Empty;

    public string StoreCode { get; set; } = string.Empty;

    public string SaleStatus { get; set; } = string.Empty;

    public decimal RefundedAmount { get; set; }

    public decimal RestockedTotalQuantity { get; set; }

    public DateTimeOffset RefundedAt { get; set; }

    public int RefundedByUserId { get; set; }
}