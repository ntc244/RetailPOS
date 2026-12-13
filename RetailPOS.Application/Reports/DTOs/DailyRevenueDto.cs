
namespace RetailPOS.Application.Reports.DTOs;

public sealed class DailyRevenueDto
{
    // Ngày bán hàng theo múi giờ cửa hàng
    public DateOnly Date { get; init; }

    // Số hóa đơn hoàn tất trong ngày
    public int CompletedSaleCount { get; init; }

    // Tổng doanh thu trong ngày
    public decimal Revenue { get; init; }
}
