using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class InventoryBalanceConfiguration
    : IEntityTypeConfiguration<InventoryBalance>
    {
        public void Configure(
            EntityTypeBuilder<InventoryBalance> builder)
        {
            builder.ToTable("InventoryBalances", table =>
            {
                // Không cho phép tồn kho âm
                table.HasCheckConstraint(
                    "CK_InventoryBalances_QuantityOnHand",
                    "[QuantityOnHand] >= 0");
            });

            // Primary Key
            builder.HasKey(x => x.InventoryBalanceId);

            // Số lượng tồn kho
            builder.Property(x => x.QuantityOnHand)
                .HasPrecision(18, 4)
                .IsRequired();

            // Thời điểm cập nhật
            builder.Property(x => x.UpdatedAt)
                .HasColumnType("datetimeoffset");

            // Kiểm soát cập nhật đồng thời
            builder.Property(x => x.RowVersion)
                .IsRowVersion();

            // Mỗi sản phẩm chỉ có một tồn kho tại mỗi cửa hàng
            builder.HasIndex(x => new
            {
                x.StoreId,
                x.ProductId
            }).IsUnique();

            // Quan hệ với Stores
            builder.HasOne(x => x.Store)
                .WithMany(x => x.InventoryBalances)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Quan hệ với Products
            builder.HasOne(x => x.Product)
                .WithMany(x => x.InventoryBalances)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
