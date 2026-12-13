
namespace RetailPOS.Application.Reports.DTOs;

public sealed class ShiftRevenueDto
{
    // ID ca thu ngân
    public int CashierShiftId { get; init; }

    // Mã ca thu ngân
    public string ShiftNumber { get; init; }
        = string.Empty;

    // Mã quầy
    public string RegisterCode { get; init; }
        = string.Empty;

    // OPEN hoặc CLOSED
    public string ShiftStatus { get; init; }
        = string.Empty;

    // Số hóa đơn hoàn tất trong khoảng báo cáo
    public int CompletedSaleCount { get; init; }

    // Doanh thu trong khoảng báo cáo
    public decimal TotalRevenue { get; init; }
}
