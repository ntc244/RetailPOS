
namespace RetailPOS.Application.Products.DTOs;

public sealed class CategoryLookupDto
{
    public int CategoryId { get; set; }

    public string CategoryCode { get; set; } = string.Empty;

    public string CategoryName { get; set; } = string.Empty;
}
