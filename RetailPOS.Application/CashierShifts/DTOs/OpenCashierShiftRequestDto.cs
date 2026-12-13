
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.CashierShifts.DTOs;

public sealed class OpenCashierShiftRequestDto
{
    [Required]
    [Range(
        typeof(decimal),
        "0",
        "99999999999999",
        ErrorMessage = "Opening cash amount must be non-negative.")]
    public decimal? OpeningCashAmount { get; init; }
}
