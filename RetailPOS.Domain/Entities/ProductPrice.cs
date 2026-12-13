using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class ProductPrice
    {
        public int ProductPriceId { get; set; }

        public int StoreId { get; set; }

        public int ProductId { get; set; }

        public decimal SellingPrice { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        public byte[] RowVersion { get; set; } = [];

        // Navigation Properties
        public Store Store { get; set; } = null!;

        public Product Product { get; set; } = null!;
    }
}
