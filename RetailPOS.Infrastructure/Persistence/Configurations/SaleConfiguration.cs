using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class SaleConfiguration
    : IEntityTypeConfiguration<Sale>
    {
        public void Configure(EntityTypeBuilder<Sale> builder)
        {
            builder.ToTable("Sales", table =>
            {
                table.HasCheckConstraint(
                    "CK_Sales_Amounts",
                    "[Subtotal] >= 0 AND " +
                    "[DiscountTotal] >= 0 AND " +
                    "[TaxTotal] >= 0 AND " +
                    "[GrandTotal] >= 0");
            });

            // Primary Key
            builder.HasKey(x => x.SaleId);

            // Số hóa đơn
            builder.Property(x => x.SaleNumber)
                .IsRequired()
                .HasMaxLength(50);

            // Không trùng số hóa đơn trong một cửa hàng
            builder.HasIndex(x => new
            {
                x.StoreId,
                x.SaleNumber
            }).IsUnique();

            // Mã chống tạo hóa đơn trùng lặp
            builder.Property(x => x.CheckoutRequestId)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasIndex(x => x.CheckoutRequestId)
                .IsUnique();

            // Đơn vị tiền tệ
            builder.Property(x => x.CurrencyCode)
                .IsRequired()
                .HasMaxLength(3);

            // Các khoản tiền
            builder.Property(x => x.Subtotal)
                .HasPrecision(18, 4);

            builder.Property(x => x.DiscountTotal)
                .HasPrecision(18, 4);

            builder.Property(x => x.TaxTotal)
                .HasPrecision(18, 4);

            builder.Property(x => x.GrandTotal)
                .HasPrecision(18, 4);

            // Trạng thái hóa đơn
            builder.Property(x => x.SaleStatus)
                .IsRequired()
                .HasMaxLength(30);

            // Lý do hủy hóa đơn
            builder.Property(x => x.VoidReason)
                .HasMaxLength(500);

            // Thời gian
            builder.Property(x => x.SoldAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            // Hóa đơn thuộc một cửa hàng
            builder.HasOne(x => x.Store)
                .WithMany(x => x.Sales)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.NoAction);


            // Hóa đơn phải sử dụng quầy thuộc đúng cửa hàng
            builder.HasOne(x => x.Register)
                .WithMany(x => x.Sales)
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



            // Hóa đơn phải thuộc đúng cửa hàng, quầy và ca
            builder.HasOne(x => x.CashierShift)
                .WithMany(x => x.Sales)
                .HasForeignKey(x => new
                {
                    x.StoreId,
                    x.RegisterId,
                    x.CashierShiftId
                })
                .HasPrincipalKey(x => new
                {
                    x.StoreId,
                    x.RegisterId,
                    x.CashierShiftId
                })
                .OnDelete(DeleteBehavior.NoAction);


            // Nhân viên tạo hóa đơn
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.CreatedByUserId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
