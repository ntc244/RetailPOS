
namespace RetailPOS.Application.Sales.DTOs;

public sealed class SaleDetailDto
{
    public int SaleId { get; init; }

    public string SaleNumber { get; init; }
        = string.Empty;

    public string StoreCode { get; init; }
        = string.Empty;

    public string RegisterCode { get; init; }
        = string.Empty;

    public int CashierShiftId { get; init; }

    public DateTimeOffset SoldAt { get; init; }

    public string CurrencyCode { get; init; }
        = string.Empty;

    public decimal Subtotal { get; init; }

    public decimal DiscountTotal { get; init; }

    public decimal TaxTotal { get; init; }

    public decimal GrandTotal { get; init; }

    public string SaleStatus { get; init; }
        = string.Empty;

    public IReadOnlyList<CreateSaleItemResponseDto> Items
    { get; init; }
        = Array.Empty<CreateSaleItemResponseDto>();

    public IReadOnlyList<SalePaymentDetailDto> Payments
    { get; init; }
        = Array.Empty<SalePaymentDetailDto>();
}
