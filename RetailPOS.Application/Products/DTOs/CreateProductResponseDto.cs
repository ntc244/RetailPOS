
namespace RetailPOS.Application.Products.DTOs;

public sealed class CreateProductResponseDto
{
    public int ProductId { get; set; }

    public string SKU { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;

    public int? CategoryId { get; set; }
    public string UnitName { get; set; } = string.Empty;

    public string? PrimaryBarcode { get; set; }

    public string StoreCode { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = string.Empty;

    public decimal SellingPrice { get; set; }
    public bool IsActive { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
