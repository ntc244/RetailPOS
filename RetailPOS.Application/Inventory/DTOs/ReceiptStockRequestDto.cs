
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Inventory.DTOs;

public sealed class ReceiptStockRequestDto
{
    public int? SupplierId { get; set; }
    // San pham can nhap
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    // So luong nhap kho: phai duong
    [Range(
        typeof(decimal),
        "0.0001",
        "99999999999999.9999"
    )]
    public decimal Quantity { get; set; }

    // Ma yeu cau duy nhat, chong nhap trung
    [Required]
    [MaxLength(100)]
    public string MovementRequestId { get; set; }
        = string.Empty;

    // Ghi chu nhap hang
    [MaxLength(500)]
    public string? Reason { get; set; }
}
