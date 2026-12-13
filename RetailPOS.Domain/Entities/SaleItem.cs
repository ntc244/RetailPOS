using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class SaleItem
    {
        public int SaleItemId { get; set; }

        public int SaleId { get; set; }

        public int ProductId { get; set; }

        public int LineNumber { get; set; }

        public string SKUAtSale { get; set; } = string.Empty;

        public string ProductNameAtSale { get; set; } = string.Empty;

        public string UnitNameAtSale { get; set; } = string.Empty;

        public decimal Quantity { get; set; }

        public decimal UnitPrice { get; set; }

        public decimal DiscountAmount { get; set; }

        public decimal TaxAmount { get; set; }

        public decimal LineTotal { get; set; }


        public decimal? UnitCostAtSale { get; set; }


        // Navigation Properties
        public Sale Sale { get; set; } = null!;

        public Product Product { get; set; } = null!;
    }
}
