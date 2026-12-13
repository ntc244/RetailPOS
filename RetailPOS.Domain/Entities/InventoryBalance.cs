using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class InventoryBalance
    {
        public int InventoryBalanceId { get; set; }

        public int StoreId { get; set; }

        public int ProductId { get; set; }

        public decimal QuantityOnHand { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        public byte[] RowVersion { get; set; } = [];

        // Navigation Properties
        public Store Store { get; set; } = null!;

        public Product Product { get; set; } = null!;

        public ICollection<StockMovement> StockMovements { get; set; }
            = new List<StockMovement>();
    }
}
