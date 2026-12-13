using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class User
    {
        public int UserId { get; set; }

        public string UserName { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTimeOffset CreatedAt { get; set; }

        public DateTimeOffset UpdatedAt { get; set; }

        // Navigation Property
        public ICollection<UserStoreRole> UserStoreRoles { get; set; }
            = new List<UserStoreRole>();


        public ICollection<AuditLog> AuditLogs { get; set; }
            = new List<AuditLog>();

    }
}
