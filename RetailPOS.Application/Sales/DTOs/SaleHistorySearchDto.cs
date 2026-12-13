
namespace RetailPOS.Application.Sales.DTOs;

// Các điều kiện tìm kiếm
public sealed class SaleHistorySearchDto
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    public string? SaleNumber { get; set; }
    public string? RegisterCode { get; set; }

    public int? CashierShiftId { get; set; }

    // Ngày địa phương của cửa hàng
    public DateOnly? FromDate { get; set; }
    public DateOnly? ToDate { get; set; }
}

// Kết quả tìm kiếm có phân trang
public sealed class SaleHistoryPageDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }

    public int TotalCount { get; set; }

    public IReadOnlyList<SaleSummaryDto> Items { get; set; }
        = Array.Empty<SaleSummaryDto>();
}
