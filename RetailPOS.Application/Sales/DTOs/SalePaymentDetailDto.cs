
namespace RetailPOS.Application.Sales.DTOs;

public sealed class SalePaymentDetailDto
{
    public int PaymentId { get; init; }

    public string PaymentMethod { get; init; }
        = string.Empty;

    public decimal Amount { get; init; }

    public string PaymentStatus { get; init; }
        = string.Empty;

    public decimal? CashTendered { get; init; }

    public decimal? ChangeGiven { get; init; }

    public string? ReferenceNumber { get; init; }

    public DateTimeOffset? ConfirmedAt { get; init; }
}
