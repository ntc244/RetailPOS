
namespace RetailPOS.Application.Products.DTOs;

public sealed class StoreProductDto
{
    public int ProductId { get; init; }

    public string SKU { get; init; } = string.Empty;

    public string ProductName { get; init; } = string.Empty;

    public string? CategoryName { get; init; }

    public string UnitName { get; init; } = string.Empty;

    public string? PrimaryBarcode { get; init; }

    public string? PrimaryBarcodeType { get; init; }

    public decimal SellingPrice { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public decimal QuantityOnHand { get; init; }

    public int? CategoryId { get; init; }

    public DateTimeOffset ProductUpdatedAt { get; init; }

    public byte[] PriceRowVersion { get; init; } = [];

}
