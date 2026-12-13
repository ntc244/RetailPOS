
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Products.DTOs;
using RetailPOS.Application.Products.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class ProductQueryService : IProductQueryService
{
    private readonly RetailPosDbContext _db;

    public ProductQueryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<StoreProductDto>?>
        GetByStoreCodeAsync(
            string storeCode,
            CancellationToken cancellationToken = default)
    {
        // 1. Tìm cửa hàng đang hoạt động
        var store = await _db.Stores
            .AsNoTracking()
            .Where(x =>
                x.StoreCode == storeCode &&
                x.IsActive)
            .Select(x => new
            {
                x.StoreId,
                x.CurrencyCode
            })
            .SingleOrDefaultAsync(cancellationToken);

        // Không tìm thấy cửa hàng
        if (store == null)
        {
            return null;
        }

        // 2. Lấy sản phẩm đang bán tại cửa hàng
        var products = await _db.ProductPrices
            .AsNoTracking()
            .Where(x =>
                x.StoreId == store.StoreId &&
                x.IsActive &&
                x.Product.IsActive)
            .OrderBy(x => x.Product.ProductName)
            .Select(x => new StoreProductDto
            {
                ProductId = x.ProductId,
                ProductUpdatedAt = x.Product.UpdatedAt,

                PriceRowVersion = x.RowVersion,


                SKU = x.Product.SKU,

                ProductName = x.Product.ProductName,

                CategoryId = x.Product.CategoryId,

                CategoryName = x.Product.Category == null
                    ? null
                    : x.Product.Category.CategoryName,

                UnitName = x.Product.UnitName,

                PrimaryBarcode = x.Product.ProductBarcodes
                    .Where(b => b.IsPrimary && b.IsActive)
                    .Select(b => b.BarcodeValue)
                    .FirstOrDefault(),

                PrimaryBarcodeType = x.Product.ProductBarcodes
                    .Where(b => b.IsPrimary && b.IsActive)
                    .Select(b => b.BarcodeType)
                    .FirstOrDefault(),

                SellingPrice = x.SellingPrice,
                CurrencyCode = store.CurrencyCode,

                QuantityOnHand = x.Product.InventoryBalances
                    .Where(b => b.StoreId == store.StoreId)
                    .Select(b => (decimal?)b.QuantityOnHand)
                    .FirstOrDefault() ?? 0m
            })
            .ToListAsync(cancellationToken);

        return products;
    }
    public async Task<StoreProductDto?> GetByBarcodeAsync(
    string storeCode,
    string barcode,
    CancellationToken cancellationToken = default)
    {
        var normalizedStoreCode = storeCode?.Trim();
        var normalizedBarcode = barcode?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedStoreCode) ||
            string.IsNullOrWhiteSpace(normalizedBarcode))
        {
            return null;
        }

        // 1. Tìm cửa hàng đang hoạt động
        var store = await _db.Stores
            .AsNoTracking()
            .Where(s =>
                s.StoreCode == normalizedStoreCode &&
                s.IsActive)
                .Select(s => new
            {
                s.StoreId,
                s.CurrencyCode
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (store == null)
        {
            return null;
        }

        // 2. Tìm sản phẩm theo mã vạch
        var product = await _db.ProductPrices
            .AsNoTracking()
            .Where(pp =>
                pp.StoreId == store.StoreId &&
                pp.IsActive &&
                pp.Product.IsActive &&
                pp.Product.ProductBarcodes.Any(b =>
                b.BarcodeValue == normalizedBarcode &&
                b.IsActive))
            .Select(pp => new StoreProductDto
            {
                ProductId = pp.ProductId,
                ProductUpdatedAt = pp.Product.UpdatedAt,

                PriceRowVersion = pp.RowVersion,


                SKU = pp.Product.SKU,

                ProductName = pp.Product.ProductName,

                CategoryId = pp.Product.CategoryId,


                CategoryName = pp.Product.Category == null
                    ? null
                    : pp.Product.Category.CategoryName,

                UnitName = pp.Product.UnitName,

                PrimaryBarcode = pp.Product.ProductBarcodes
                    .Where(b => b.IsPrimary && b.IsActive)
                    .Select(b => b.BarcodeValue)
                    .FirstOrDefault(),

                PrimaryBarcodeType = pp.Product.ProductBarcodes
                    .Where(b => b.IsPrimary && b.IsActive)
                    .Select(b => b.BarcodeType)
                    .FirstOrDefault(),

                SellingPrice = pp.SellingPrice,

                CurrencyCode = store.CurrencyCode,

                QuantityOnHand = pp.Product.InventoryBalances
                    .Where(b => b.StoreId == store.StoreId)
                    .Select(b => (decimal?)b.QuantityOnHand)
                    .FirstOrDefault() ?? 0m
            })
            .SingleOrDefaultAsync(cancellationToken);

        return product;
    }




   

}
