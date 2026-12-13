
using RetailPOS.Application.Products.DTOs;

namespace RetailPOS.Application.Products.Interfaces;

public enum CreateProductStatus
{
    Success,
    InvalidRequest,
    StoreNotFound,
    CategoryNotFound,
    Forbidden,
    DuplicateSku,
    DuplicateBarcode,
    Conflict
}

public sealed record CreateProductResult(
    CreateProductStatus Status,
    CreateProductResponseDto? Product = null,
    string? Message = null
);

public enum UpdateProductStatus
{
    Success,
    InvalidRequest,
    StoreNotFound,
    ProductNotFound,
    PriceNotFound,
    CategoryNotFound,
    Forbidden,
    Conflict
}

public sealed record UpdateProductResult(
    UpdateProductStatus Status,
    string? Message = null
);

public interface IProductManagementService
{
    Task<CreateProductResult> CreateAsync(
        string storeCode,
        int userId,
        CreateProductRequestDto request,
        CancellationToken cancellationToken = default);

    // Chinh sua thong tin san pham dung chung
    Task<UpdateProductResult> UpdateProductAsync(
        string storeCode,
        int productId,
        int userId,
        UpdateProductRequestDto request,
        CancellationToken cancellationToken = default);

    // Chinh sua gia ban tai mot cua hang
    Task<UpdateProductResult> UpdatePriceAsync(
        string storeCode,
        int productId,
        int userId,
        UpdateProductPriceRequestDto request,
        CancellationToken cancellationToken = default);

    // Cap ma vach noi bo (CODE128) cho san pham
    Task<GenerateBarcodeResult> GenerateBarcodeAsync(
        string storeCode,
        int productId,
        int userId,
        CancellationToken cancellationToken = default);
}

public enum GenerateBarcodeStatus
{
    Success,
    StoreNotFound,
    ProductNotFound,
    AlreadyHasBarcode,
    Forbidden,
    Conflict
}

public sealed record GenerateBarcodeResult(
    GenerateBarcodeStatus Status,
    string? Barcode = null,
    string? BarcodeType = null,
    string? Message = null
);
