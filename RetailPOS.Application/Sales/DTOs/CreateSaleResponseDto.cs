
namespace RetailPOS.Application.Sales.DTOs;

public sealed class CreateSaleResponseDto
{
    public long SaleId { get; init; }

    public string SaleNumber { get; init; } = string.Empty;

    public Guid CheckoutRequestId { get; init; }

    public string StoreCode { get; init; } = string.Empty;

    public string RegisterCode { get; init; } = string.Empty;

    public long CashierShiftId { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public DateTimeOffset SoldAt { get; init; }

    public decimal Subtotal { get; init; }

    public decimal DiscountTotal { get; init; }

    public decimal TaxTotal { get; init; }

    public decimal GrandTotal { get; init; }

    public string PaymentMethod { get; init; } = string.Empty;

    public decimal CashTendered { get; init; }

    public decimal ChangeGiven { get; init; }

    public string PaymentStatus { get; init; } = string.Empty;

    public string SaleStatus { get; init; } = string.Empty;

    public IReadOnlyList<CreateSaleItemResponseDto> Items
    { get; init; } = Array.Empty<CreateSaleItemResponseDto>();
}
