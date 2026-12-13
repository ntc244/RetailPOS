using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Domain.Entities
{
    public class Role
    {
        public int RoleId { get; set; }

        public string RoleCode { get; set; } = string.Empty;

        public string RoleName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        // Navigation Property
        public ICollection<UserStoreRole> UserStoreRoles { get; set; }
            = new List<UserStoreRole>();
    }
}
