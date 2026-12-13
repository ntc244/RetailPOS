using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class ProductBarcode
    {
        public int BarcodeId { get; set; }

        public int ProductId { get; set; }

        public string BarcodeValue { get; set; } = string.Empty;

        public string BarcodeType { get; set; } = string.Empty;

        public bool IsPrimary { get; set; }

        public bool IsActive { get; set; } = true;

        // Navigation Property
        public Product Product { get; set; } = null!;
    }
}
