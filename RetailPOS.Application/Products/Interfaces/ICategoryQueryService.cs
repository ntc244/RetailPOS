
using RetailPOS.Application.Products.DTOs;

namespace RetailPOS.Application.Products.Interfaces;

public interface ICategoryQueryService
{
    Task<IReadOnlyList<CategoryLookupDto>?>
        GetActiveByStoreAsync(
            string storeCode,
            CancellationToken cancellationToken = default);
}
