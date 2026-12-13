using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class CashierShiftConfiguration
    : IEntityTypeConfiguration<CashierShift>
    {
        public void Configure(EntityTypeBuilder<CashierShift> builder)
        {
            builder.ToTable("CashierShifts", table =>
            {
                // Các khoản tiền mặt không được âm
                table.HasCheckConstraint(
                    "CK_CashierShifts_CashAmounts",
                    "[OpeningCashAmount] >= 0 AND " +
                    "([ExpectedCashAmount] IS NULL OR " +
                    "[ExpectedCashAmount] >= 0) AND " +
                    "([CountedCashAmount] IS NULL OR " +
                    "[CountedCashAmount] >= 0)");
                // Chỉ chấp nhận OPEN hoặc CLOSED
                table.HasCheckConstraint(
                    "CK_CashierShifts_ShiftStatus",
                    "[ShiftStatus] IN (N'OPEN', N'CLOSED')");
            });

            // Primary Key
            builder.HasKey(x => x.CashierShiftId);

            // Mã ca làm việc
            builder.Property(x => x.ShiftNumber)
                .IsRequired()
                .HasMaxLength(50);

            // Không trùng mã ca tại cùng một quầy
            builder.HasIndex(x => new
            {
                x.RegisterId,
                x.ShiftNumber
            }).IsUnique();

            // Chỉ cho phép một ca OPEN trên mỗi quầy
            builder.HasIndex(
                x => x.RegisterId,
                "UX_CashierShifts_OneOpenPerRegister")
                .IsUnique()
                .HasFilter("[ShiftStatus] = 'OPEN'");

            // Tiền đầu ca
            builder.Property(x => x.OpeningCashAmount)
                .HasPrecision(18, 4);

            // Tiền dự kiến cuối ca
            builder.Property(x => x.ExpectedCashAmount)
                .HasPrecision(18, 4);

            // Tiền kiểm đếm thực tế
            builder.Property(x => x.CountedCashAmount)
                .HasPrecision(18, 4);

            // Trạng thái ca
            builder.Property(x => x.ShiftStatus)
                .IsRequired()
                .HasMaxLength(30);

            // Thời gian mở và đóng ca
            builder.Property(x => x.OpenedAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.ClosedAt)
                .HasColumnType("datetimeoffset");

            // Kiểm soát cập nhật đồng thời
            builder.Property(x => x.RowVersion)
                .IsRowVersion();

            // Quan hệ CashierShifts → Stores
            builder.HasOne(x => x.Store)
                .WithMany(x => x.CashierShifts)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.NoAction);


            // Quan hệ CashierShifts → Registers
            // Ca thu ngân phải thuộc đúng quầy và cửa hàng
            builder.HasOne(x => x.Register)
                .WithMany(x => x.CashierShifts)
                .HasForeignKey(x => new
                {
                    x.StoreId,
                    x.RegisterId
                })
                .HasPrincipalKey(x => new
                {
                    x.StoreId,
                    x.RegisterId
                })
                .OnDelete(DeleteBehavior.NoAction);


            // Nhân viên mở ca
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.OpenedByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            // Nhân viên đóng ca
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.ClosedByUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
