
using RetailPOS.Application.Sales.DTOs;

namespace RetailPOS.Application.Sales.Interfaces;

public interface ISaleQueryService
{
    Task<IReadOnlyList<SaleSummaryDto>?> GetRecentSalesAsync(
        string storeCode,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<SaleDetailDto?> GetSaleDetailAsync(
        string storeCode,
        int saleId,
        CancellationToken cancellationToken = default);

    Task<SaleHistoryPageDto?> SearchSalesAsync(
        string storeCode,
        SaleHistorySearchDto search,
        CancellationToken cancellationToken = default);

}
