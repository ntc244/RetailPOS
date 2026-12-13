
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Sales.DTOs;

public sealed class CreateSaleItemRequestDto
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; init; }

    [Range(
        typeof(decimal),
        "0.0001",
        "999999",
        ErrorMessage = "Quantity must be greater than zero.")]
    public decimal Quantity { get; init; }
}
