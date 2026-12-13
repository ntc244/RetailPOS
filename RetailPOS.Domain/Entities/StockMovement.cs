using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class StockMovement
    {
        public int StockMovementId { get; set; }

        public int InventoryBalanceId { get; set; }

        public string MovementType { get; set; } = string.Empty;

        public decimal QuantityChange { get; set; }

        public string SourceType { get; set; } = string.Empty;

        public string? SourceId { get; set; }

        public string MovementRequestId { get; set; } = string.Empty;

        public string? Reason { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        public int? PerformedByUserId { get; set; }

        // Navigation Property
        public InventoryBalance InventoryBalance { get; set; } = null!;
    }
}
