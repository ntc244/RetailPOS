using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Product
    {
        public int ProductId { get; set; }

        public string SKU { get; set; } = string.Empty;

        public string ProductName { get; set; } = string.Empty;

        public int? CategoryId { get; set; }

        public string UnitName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        // Danh mục của sản phẩm (có thể NULL)
        public Category? Category { get; set; }

        public ICollection<ProductBarcode> ProductBarcodes { get; set; }
            = new List<ProductBarcode>();

        public ICollection<ProductPrice> ProductPrices { get; set; }
            = new List<ProductPrice>();

        public ICollection<InventoryBalance> InventoryBalances { get; set; }
            = new List<InventoryBalance>();

        public ICollection<SaleItem> SaleItems { get; set; }
            = new List<SaleItem>();

    }
}
