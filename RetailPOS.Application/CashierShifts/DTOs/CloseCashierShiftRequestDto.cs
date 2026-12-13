
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.CashierShifts.DTOs;

public sealed class CloseCashierShiftRequestDto
{
    [Required]
    [Range(
        typeof(decimal),
        "0",
        "99999999999999",
        ErrorMessage = "Counted cash amount must be non-negative.")]
    public decimal? CountedCashAmount { get; init; }
}
