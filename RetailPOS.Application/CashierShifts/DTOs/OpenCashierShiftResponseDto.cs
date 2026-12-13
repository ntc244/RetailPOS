
namespace RetailPOS.Application.CashierShifts.DTOs;

public sealed class OpenCashierShiftResponseDto
{
    public long CashierShiftId { get; init; }

    public string StoreCode { get; init; } = string.Empty;

    public string RegisterCode { get; init; } = string.Empty;

    public long OpenedByUserId { get; init; }

    public decimal OpeningCashAmount { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public DateTimeOffset OpenedAt { get; init; }

    public string ShiftStatus { get; init; } = string.Empty;
}
