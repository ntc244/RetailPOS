
using RetailPOS.Application.CashierShifts.DTOs;

namespace RetailPOS.Application.CashierShifts.Interfaces;

public enum OpenCashierShiftStatus
{
    Success,
    InvalidAmount,
    StoreNotFound,
    RegisterNotFound,
    Forbidden,
    AlreadyOpen
}

public sealed record OpenCashierShiftResult(
    OpenCashierShiftStatus Status,
    OpenCashierShiftResponseDto? Shift = null);

public enum CloseCashierShiftStatus
{
    Success,
    InvalidAmount,
    StoreNotFound,
    RegisterNotFound,
    ShiftNotFound,
    Forbidden,
    ShiftNotOpen,
    SalesPresent,
    ConcurrencyConflict
}

public sealed record CloseCashierShiftResult(
    CloseCashierShiftStatus Status,
    CloseCashierShiftResponseDto? Shift = null);

public interface ICashierShiftService
{
    Task<OpenCashierShiftResult> OpenAsync(
        string storeCode,
        string registerCode,
        int openedByUserId,
        decimal openingCashAmount,
        CancellationToken cancellationToken = default);

    Task<CloseCashierShiftResult> CloseAsync(
        string storeCode,
        string registerCode,
        long cashierShiftId,
        int closedByUserId,
        decimal countedCashAmount,
        CancellationToken cancellationToken = default);

}
