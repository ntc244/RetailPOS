using System;
using System.Collections.Generic;
using System.Net.ServerSentEvents;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Sale
    {
        public int SaleId { get; set; }

        public int StoreId { get; set; }

        public int RegisterId { get; set; }

        public int CashierShiftId { get; set; }

        public string SaleNumber { get; set; } = string.Empty;

        public string CheckoutRequestId { get; set; } = string.Empty;

        public DateTimeOffset SoldAt { get; set; }

        public string CurrencyCode { get; set; } = string.Empty;

        public decimal Subtotal { get; set; }

        public decimal DiscountTotal { get; set; }

        public decimal TaxTotal { get; set; }

        public decimal GrandTotal { get; set; }

        public string SaleStatus { get; set; } = string.Empty;

        public string? VoidReason { get; set; }

        public DateTimeOffset? VoidedAt { get; set; }

        public int? VoidedByUserId { get; set; }

        public int CreatedByUserId { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        // Navigation Properties
        public Store Store { get; set; } = null!;

        public Register Register { get; set; } = null!;

        public ICollection<SaleItem> SaleItems { get; set; }
            = new List<SaleItem>();

        public CashierShift CashierShift { get; set; } = null!;

        public ICollection<Payment> Payments { get; set; }
            = new List<Payment>();

    }
}
