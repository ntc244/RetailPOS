
using RetailPOS.Application.Sales.DTOs;

namespace RetailPOS.Application.Sales.Interfaces;

public enum CreateSaleStatus
{
    Success,
    InvalidRequest,
    StoreNotFound,
    RegisterNotFound,
    ShiftNotOpen,
    Forbidden,
    ProductNotSellable,
    InsufficientStock,
    Conflict
}

public sealed record CreateSaleResult(
    CreateSaleStatus Status,
    CreateSaleResponseDto? Sale = null,
    string? Message = null);

public interface ISaleService
{
    Task<CreateSaleResult> CreateAsync(
        string storeCode,
        string registerCode,
        long cashierShiftId,
        int createdByUserId,
        CreateSaleRequestDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, VoidSaleResponseDto? Data)> VoidSaleAsync(
        string storeCode,
        int saleId,
        int performedByUserId,
        VoidSaleRequestDto? request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, RefundSaleResponseDto? Data)> RefundSaleAsync(
        string storeCode,
        int saleId,
        int performedByUserId,
        RefundSaleRequestDto request,
        CancellationToken cancellationToken = default
    );
}
