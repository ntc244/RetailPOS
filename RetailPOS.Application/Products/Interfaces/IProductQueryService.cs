
using RetailPOS.Application.Products.DTOs;

namespace RetailPOS.Application.Products.Interfaces;

public interface IProductQueryService
{
    Task<IReadOnlyList<StoreProductDto>?>
        GetByStoreCodeAsync(
            string storeCode,
            CancellationToken cancellationToken = default);


    Task<StoreProductDto?> GetByBarcodeAsync(
        string storeCode,
        string barcode,
        CancellationToken cancellationToken = default);

}
