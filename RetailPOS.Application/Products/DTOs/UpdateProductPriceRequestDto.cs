
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Products.DTOs;

public sealed class UpdateProductPriceRequestDto
{
    [Range(
        typeof(decimal),
        "0.0001",
        "99999999999999.9999"
    )]
    public decimal SellingPrice { get; set; }

    [Required]
    public string ExpectedPriceRowVersion { get; set; }
        = string.Empty;

}
