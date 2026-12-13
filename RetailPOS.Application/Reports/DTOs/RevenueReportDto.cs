
namespace RetailPOS.Application.Reports.DTOs;

public sealed class RevenueReportDto
{
    // Cửa hàng
    public string StoreCode { get; init; }
        = string.Empty;

    // Đơn vị tiền: TWD hoặc VND
    public string CurrencyCode { get; init; }
        = string.Empty;

    // Múi giờ dùng để tính ngày báo cáo
    public string TimeZoneId { get; init; }
        = string.Empty;

    // Khoảng thời gian báo cáo
    public DateOnly FromDate { get; init; }

    public DateOnly ToDate { get; init; }

    // Tổng số hóa đơn hoàn tất
    public int CompletedSaleCount { get; init; }

    // Tổng doanh thu
    public decimal TotalRevenue { get; init; }

    // Trung bình mỗi hóa đơn
    public decimal AverageSaleValue { get; init; }

    // Doanh thu chi tiết từng ngày
    public IReadOnlyList<DailyRevenueDto> DailyRevenues
    { get; init; }
        = Array.Empty<DailyRevenueDto>();
}

