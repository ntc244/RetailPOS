using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Payment
    {
        public int PaymentId { get; set; }

        public int SaleId { get; set; }

        public string PaymentMethod { get; set; } = string.Empty;

        public decimal Amount { get; set; }

        public string PaymentStatus { get; set; } = string.Empty;

        public decimal? CashTendered { get; set; }

        public decimal? ChangeGiven { get; set; }

        public string? ReferenceNumber { get; set; }

        public string? ProviderCode { get; set; }

        public string? ProviderTransactionId { get; set; }

        public string PaymentRequestId { get; set; } = string.Empty;

        public DateTimeOffset? ConfirmedAt { get; set; }

        public int? ConfirmedByUserId { get; set; }

        public DateTimeOffset CreatedAt { get; set; }

        // Navigation Property
        public Sale Sale { get; set; } = null!;
    }
}
