
namespace RetailPOS.Application.Reports.DTOs;

public sealed class PaymentMethodRevenueDto
{
    // CASH, CARD, E_WALLET... 
    public string PaymentMethod { get; init; }
        = string.Empty;

    // Số bản ghi thanh toán đã xác nhận
    public int ConfirmedPaymentCount { get; init; }

    // Tổng số tiền đã xác nhận
    public decimal ConfirmedAmount { get; init; }
}
