using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class SaleItemConfiguration
    : IEntityTypeConfiguration<SaleItem>
    {
        public void Configure(EntityTypeBuilder<SaleItem> builder)
        {
            builder.ToTable("SaleItems", table =>
            {
                table.HasCheckConstraint(
                    "CK_SaleItems_Quantity",
                    "[Quantity] > 0");

                table.HasCheckConstraint(
                    "CK_SaleItems_Amounts",
                    "[UnitPrice] >= 0 AND " +
                    "[DiscountAmount] >= 0 AND " +
                    "[TaxAmount] >= 0 AND " +
                    "[LineTotal] >= 0 AND " +
                    "[UnitCostAtSale] >= 0");

                table.HasCheckConstraint(
                    "CK_SaleItems_LineNumber",
                    "[LineNumber] > 0");
            });

            // Primary Key
            builder.HasKey(x => x.SaleItemId);

            // Số thứ tự dòng sản phẩm
            builder.Property(x => x.LineNumber)
                .IsRequired();

            // Không trùng dòng trong cùng hóa đơn
            builder.HasIndex(x => new
            {
                x.SaleId,
                x.LineNumber
            }).IsUnique();

            // Snapshot thông tin sản phẩm
            builder.Property(x => x.SKUAtSale)
                .IsRequired()
                .HasMaxLength(60);

            builder.Property(x => x.ProductNameAtSale)
                .IsRequired()
                .HasMaxLength(200);

            builder.Property(x => x.UnitNameAtSale)
                .IsRequired()
                .HasMaxLength(30);

            // Số lượng và các khoản tiền
            builder.Property(x => x.Quantity)
                .HasPrecision(18, 4);

            builder.Property(x => x.UnitPrice)
                .HasPrecision(18, 4);

            builder.Property(x => x.DiscountAmount)
                .HasPrecision(18, 4);

            builder.Property(x => x.TaxAmount)
                .HasPrecision(18, 4);

            builder.Property(x => x.LineTotal)
                .HasPrecision(18, 4);

            builder.Property(x => x.UnitCostAtSale)
                .HasPrecision(18, 4)
                .IsRequired(false);

            // Quan hệ với Sales
            builder.HasOne(x => x.Sale)
                .WithMany(x => x.SaleItems)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.NoAction);

            // Quan hệ với Products
            builder.HasOne(x => x.Product)
                .WithMany(x => x.SaleItems)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
