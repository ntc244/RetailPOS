
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Products.DTOs;

public sealed class UpdateProductRequestDto
{
    [Required]
    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int? CategoryId { get; set; }

    [Required]
    [MaxLength(30)]
    public string UnitName { get; set; } = string.Empty;

    [Required]
    public DateTimeOffset? ExpectedProductUpdatedAt { get; set; }

}
