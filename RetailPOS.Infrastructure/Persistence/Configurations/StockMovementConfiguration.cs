using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class StockMovementConfiguration
    : IEntityTypeConfiguration<StockMovement>
    {
        public void Configure(
            EntityTypeBuilder<StockMovement> builder)
        {
            builder.ToTable("StockMovements", table =>
            {
                // Mỗi biến động phải làm thay đổi số lượng
                table.HasCheckConstraint(
                    "CK_StockMovements_QuantityChange",
                    "[QuantityChange] <> 0");
            });

            // Primary Key
            builder.HasKey(x => x.StockMovementId);

            // Loại biến động kho
            builder.Property(x => x.MovementType)
                .IsRequired()
                .HasMaxLength(30);

            // Số lượng thay đổi (+ hoặc -)
            builder.Property(x => x.QuantityChange)
                .HasPrecision(18, 4)
                .IsRequired();

            // Loại nguồn phát sinh
            builder.Property(x => x.SourceType)
                .IsRequired()
                .HasMaxLength(30);

            // ID của nguồn phát sinh
            builder.Property(x => x.SourceId)
                .HasMaxLength(100);

            // Mã chống ghi trùng
            builder.Property(x => x.MovementRequestId)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasIndex(x => x.MovementRequestId)
                .IsUnique();

            // Lý do điều chỉnh
            builder.Property(x => x.Reason)
                .HasMaxLength(500);

            // Thời điểm tạo
            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            // Index hỗ trợ xem lịch sử kho
            builder.HasIndex(x => new
            {
                x.InventoryBalanceId,
                x.CreatedAt
            });

            // Quan hệ với InventoryBalances
            builder.HasOne(x => x.InventoryBalance)
                .WithMany(x => x.StockMovements)
                .HasForeignKey(x => x.InventoryBalanceId)
                .OnDelete(DeleteBehavior.Restrict);

            // Người thực hiện (FK cho phép NULL)   
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.PerformedByUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
