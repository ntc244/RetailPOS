using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class UserStoreRole
    {
        public int UserStoreRoleId { get; set; }

        public int UserId { get; set; }

        public int RoleId { get; set; }

        public int StoreId { get; set; }

        public DateTimeOffset AssignedAt { get; set; }

        public int? AssignedByUserId { get; set; }

        // Navigation Properties
        public User User { get; set; } = null!;

        public Role Role { get; set; } = null!;

        public Store Store { get; set; } = null!;
    }
}
