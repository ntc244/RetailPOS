
namespace RetailPOS.Application.Sales.DTOs;

public sealed class CreateSaleItemResponseDto
{
    public int ProductId { get; init; }

    public string SKU { get; init; } = string.Empty;

    public string ProductName { get; init; } = string.Empty;

    public string UnitName { get; init; } = string.Empty;

    public decimal Quantity { get; init; }

    public decimal UnitPrice { get; init; }

    public decimal DiscountAmount { get; init; }

    public decimal TaxAmount { get; init; }

    public decimal LineTotal { get; init; }
}
