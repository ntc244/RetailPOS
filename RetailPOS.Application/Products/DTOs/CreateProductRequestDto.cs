
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Products.DTOs;

public sealed class CreateProductRequestDto : IValidatableObject
{
    // SKU: ma san pham duy nhat
    [Required]
    [MaxLength(60)]
    public string SKU { get; set; } = string.Empty;

    // Ten san pham
    [Required]
    [MaxLength(200)]
    public string ProductName { get; set; } = string.Empty;

    // Danh muc co the de trong
    [Range(1, int.MaxValue)]
    public int? CategoryId { get; set; }

    // Don vi tinh: Bottle, Can, Pack...
    [Required]
    [MaxLength(30)]
    public string UnitName { get; set; } = string.Empty;

    // Ma vach chinh, khong bat buoc
    [MaxLength(100)]
    public string? PrimaryBarcode { get; set; }

    // Loai ma vach, nhap khi co ma vach
    [MaxLength(30)]
    public string? BarcodeType { get; set; }

    // Gia ban cua cua hang dang tao
    [Range(
        typeof(decimal),
        "0.0001",
        "99999999999999.9999"
    )]
    public decimal SellingPrice { get; set; }

    // Kiem tra su phu thuoc giua
    // ma vach va loai ma vach
    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        bool hasBarcode =
            !string.IsNullOrWhiteSpace(PrimaryBarcode);

        bool hasBarcodeType =
            !string.IsNullOrWhiteSpace(BarcodeType);

        if (hasBarcode != hasBarcodeType)
        {
            yield return new ValidationResult(
                "Barcode and BarcodeType must be provided together.",
                new[]
                {
                    nameof(PrimaryBarcode),
                    nameof(BarcodeType)
                });
        }
    }
}
