using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Register
    {
        public int RegisterId { get; set; }

        public int StoreId { get; set; }

        public string RegisterCode { get; set; } = string.Empty;

        public string RegisterName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // Navigation Property
        public Store Store { get; set; } = null!;

        public ICollection<Sale> Sales { get; set; }
            = new List<Sale>();

        public ICollection<CashierShift> CashierShifts { get; set; }
            = new List<CashierShift>();

    }
}
