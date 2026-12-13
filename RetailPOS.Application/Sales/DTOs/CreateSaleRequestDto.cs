
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Sales.DTOs;

public sealed class CreateSaleRequestDto
{
    [Required]
    public Guid CheckoutRequestId { get; init; }

    [Required]
    [MinLength(1)]
    public List<CreateSaleItemRequestDto> Items { get; init; }
        = new();

    [Required]
    [Range(
        typeof(decimal),
        "0",
        "99999999999999",
        ErrorMessage = "Cash tendered must be non-negative.")]
    public decimal? CashTendered { get; init; }

    [Range(
        typeof(decimal),
        "0",
        "99999999999999",
        ErrorMessage = "Discount total must be non-negative.")]
    public decimal DiscountTotal { get; init; } = 0m;
}
