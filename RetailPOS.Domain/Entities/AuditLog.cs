using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class AuditLog
    {
        public long AuditLogId { get; set; }

        public int? StoreId { get; set; }

        public int? ActorUserId { get; set; }

        public string ActionCode { get; set; } = string.Empty;

        public string EntityType { get; set; } = string.Empty;

        public string EntityId { get; set; } = string.Empty;

        public string Outcome { get; set; } = string.Empty;

        public string DetailsJson { get; set; } = "{}";

        public string RequestId { get; set; } = string.Empty;

        public DateTimeOffset OccurredAt { get; set; }

        // Navigation Properties
        public Store? Store { get; set; }

        public User? ActorUser { get; set; }
    }
}
