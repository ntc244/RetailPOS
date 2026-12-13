using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class PaymentConfiguration
    : IEntityTypeConfiguration<Payment>
    {
        public void Configure(EntityTypeBuilder<Payment> builder)
        {
            builder.ToTable("Payments", table =>
            {
                // Số tiền thanh toán phải dương
                table.HasCheckConstraint(
                    "CK_Payments_Amount",
                    "[Amount] > 0");

                // Tiền khách đưa và tiền thối không được âm
                table.HasCheckConstraint(
                    "CK_Payments_CashAmounts",
                    "([CashTendered] IS NULL OR [CashTendered] >= 0) " +
                    "AND ([ChangeGiven] IS NULL OR [ChangeGiven] >= 0)");
            });

            // Primary Key
            builder.HasKey(x => x.PaymentId);

            // Phương thức thanh toán
            builder.Property(x => x.PaymentMethod)
                .IsRequired()
                .HasMaxLength(30);

            // Số tiền thanh toán
            builder.Property(x => x.Amount)
                .HasPrecision(18, 4);

            // Trạng thái thanh toán
            builder.Property(x => x.PaymentStatus)
                .IsRequired()
                .HasMaxLength(30);

            // Tiền khách đưa
            builder.Property(x => x.CashTendered)
                .HasPrecision(18, 4);

            // Tiền thối lại
            builder.Property(x => x.ChangeGiven)
                .HasPrecision(18, 4);

            // Mã tham chiếu giao dịch
            builder.Property(x => x.ReferenceNumber)
                .HasMaxLength(100);

            // Nhà cung cấp thanh toán
            builder.Property(x => x.ProviderCode)
                .HasMaxLength(50);

            builder.Property(x => x.ProviderTransactionId)
                .HasMaxLength(150);

            // Mã chống xử lý trùng
            builder.Property(x => x.PaymentRequestId)
                .IsRequired()
                .HasMaxLength(100);

            builder.HasIndex(x => x.PaymentRequestId)
                .IsUnique();

            // Không trùng mã giao dịch của nhà cung cấp
            // Chỉ áp dụng khi cả hai giá trị đều có
            builder.HasIndex(x => new
            {
                x.ProviderCode,
                x.ProviderTransactionId
            })
            .IsUnique()
            .HasFilter(
                "[ProviderCode] IS NOT NULL AND " +
                "[ProviderTransactionId] IS NOT NULL");

            // Thời điểm
            builder.Property(x => x.ConfirmedAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            // Quan hệ Payments → Sales
            builder.HasOne(x => x.Sale)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.NoAction);

            // Nhân viên xác nhận thanh toán
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.ConfirmedByUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
