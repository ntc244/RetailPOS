
using RetailPOS.Application.Reports.DTOs;

namespace RetailPOS.Application.Reports.Interfaces;

public interface IRevenueReportService
{
    // Báo cáo tổng doanh thu theo ngày
    Task<RevenueReportDto?> GetRevenueReportAsync(
        string storeCode,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default);

    // Báo cáo doanh thu theo ca và phương thức thanh toán
    Task<RevenueBreakdownReportDto?>
        GetRevenueBreakdownAsync(
            string storeCode,
            DateOnly fromDate,
            DateOnly toDate,
            CancellationToken cancellationToken = default);
}
