
namespace RetailPOS.Application.CashierShifts.DTOs;

public sealed class CloseCashierShiftResponseDto
{
    public long CashierShiftId { get; init; }

    public string ShiftNumber { get; init; } = string.Empty;

    public string StoreCode { get; init; } = string.Empty;

    public string RegisterCode { get; init; } = string.Empty;

    public long ClosedByUserId { get; init; }

    public decimal OpeningCashAmount { get; init; }

    public decimal ExpectedCashAmount { get; init; }

    public decimal CountedCashAmount { get; init; }

    public decimal DifferenceAmount { get; init; }

    public string CurrencyCode { get; init; } = string.Empty;

    public DateTimeOffset ClosedAt { get; init; }

    public string ShiftStatus { get; init; } = string.Empty;
}
