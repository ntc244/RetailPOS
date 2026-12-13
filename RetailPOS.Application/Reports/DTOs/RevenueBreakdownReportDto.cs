
namespace RetailPOS.Application.Reports.DTOs;

public sealed class RevenueBreakdownReportDto
{
    // Thông tin cửa hàng
    public string StoreCode { get; init; }
        = string.Empty;

    public string CurrencyCode { get; init; }
        = string.Empty;

    public string TimeZoneId { get; init; }
        = string.Empty;

    // Khoảng thời gian báo cáo
    public DateOnly FromDate { get; init; }

    public DateOnly ToDate { get; init; }

    // Tổng hóa đơn và doanh thu
    public int CompletedSaleCount { get; init; }

    public decimal TotalRevenue { get; init; }

    // Tổng tiền thanh toán đã xác nhận
    public decimal ConfirmedPaymentAmount { get; init; }

    // Danh sách doanh thu theo ca
    public IReadOnlyList<ShiftRevenueDto> ShiftRevenues
    { get; init; }
        = Array.Empty<ShiftRevenueDto>();

    // Danh sách theo phương thức thanh toán
    public IReadOnlyList<PaymentMethodRevenueDto>
        PaymentMethods
    { get; init; }
        = Array.Empty<PaymentMethodRevenueDto>();
}
