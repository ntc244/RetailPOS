using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Store
    {
        public int StoreId { get; set; }

        public string StoreCode { get; set; } = string.Empty;

        public string StoreName { get; set; } = string.Empty;

        public string CountryCode { get; set; } = string.Empty;

        public string CurrencyCode { get; set; } = string.Empty;

        public string TimeZoneId { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public ICollection<Register> Registers { get; set; }
            = new List<Register>();

        public ICollection<ProductPrice> ProductPrices { get; set; }
            = new List<ProductPrice>();


        public ICollection<InventoryBalance> InventoryBalances { get; set; }
            = new List<InventoryBalance>();

        public ICollection<Sale> Sales { get; set; }
            = new List<Sale>();

        public ICollection<CashierShift> CashierShifts { get; set; }
            = new List<CashierShift>();

        public ICollection<UserStoreRole> UserStoreRoles { get; set; }
            = new List<UserStoreRole>();

        public ICollection<AuditLog> AuditLogs { get; set; }
            = new List<AuditLog>();

    }
}
