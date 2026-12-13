using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class CashierShift
    {
        public int CashierShiftId { get; set; }

        public int StoreId { get; set; }

        public int RegisterId { get; set; }

        public string ShiftNumber { get; set; } = string.Empty;

        public int OpenedByUserId { get; set; }

        public DateTimeOffset OpenedAt { get; set; }

        public decimal OpeningCashAmount { get; set; }

        public int? ClosedByUserId { get; set; }

        public DateTimeOffset? ClosedAt { get; set; }

        public decimal? ExpectedCashAmount { get; set; }

        public decimal? CountedCashAmount { get; set; }

        public string ShiftStatus { get; set; } = string.Empty;

        public byte[] RowVersion { get; set; } = [];

        // Navigation Properties
        public Store Store { get; set; } = null!;

        public Register Register { get; set; } = null!;

        public ICollection<Sale> Sales { get; set; }
            = new List<Sale>();
    }
}
