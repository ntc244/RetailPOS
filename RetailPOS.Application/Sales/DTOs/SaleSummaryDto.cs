
namespace RetailPOS.Application.Sales.DTOs;

public sealed class SaleSummaryDto
{
    public int SaleId { get; init; }

    public string SaleNumber { get; init; } = string.Empty;

    public string StoreCode { get; init; } = string.Empty;

    public string RegisterCode { get; init; } = string.Empty;

    public int CashierShiftId { get; init; }

    public DateTimeOffset SoldAt { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public decimal GrandTotal { get; init; }

    public string SaleStatus { get; init; } = string.Empty;
}
