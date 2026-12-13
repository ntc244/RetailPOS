using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class RoleConfiguration
    : IEntityTypeConfiguration<Role>
    {
        public void Configure(EntityTypeBuilder<Role> builder)
        {
            builder.ToTable("Roles");

            // Primary Key
            builder.HasKey(x => x.RoleId);

            // Mã vai trò
            builder.Property(x => x.RoleCode)
                .IsRequired()
                .HasMaxLength(30);

            builder.HasIndex(x => x.RoleCode)
                .IsUnique();

            // Tên vai trò
            builder.Property(x => x.RoleName)
                .IsRequired()
                .HasMaxLength(100);

            // Mô tả
            builder.Property(x => x.Description)
                .HasMaxLength(500);

            // Trạng thái hoạt động
            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Dữ liệu vai trò mặc định
            builder.HasData(
                new Role
                {
                    RoleId = 1,
                    RoleCode = "ADMIN",
                    RoleName = "Administrator",
                    Description = "System administrator",
                    IsActive = true
                },
                new Role
                {
                    RoleId = 2,
                    RoleCode = "MANAGER",
                    RoleName = "Store Manager",
                    Description = "Store management",
                    IsActive = true
                },
                new Role
                {
                    RoleId = 3,
                    RoleCode = "CASHIER",
                    RoleName = "Cashier",
                    Description = "Point of sale operator",
                    IsActive = true
                }
            );

        }
    }
}
