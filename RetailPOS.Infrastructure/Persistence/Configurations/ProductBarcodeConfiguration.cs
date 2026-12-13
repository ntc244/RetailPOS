using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class ProductBarcodeConfiguration
    : IEntityTypeConfiguration<ProductBarcode>
    {
        public void Configure(EntityTypeBuilder<ProductBarcode> builder)
        {
            builder.ToTable("ProductBarcodes");

            // Primary Key
            builder.HasKey(x => x.BarcodeId);

            // Giá trị mã vạch
            builder.Property(x => x.BarcodeValue)
                .IsRequired()
                .HasMaxLength(100);

            // Mỗi mã vạch là duy nhất
            builder.HasIndex(x => x.BarcodeValue)
                .IsUnique();

            // Mỗi sản phẩm có tối đa một mã vạch chính đang hoạt động
            builder.HasIndex(
                x => x.ProductId,
                "UX_ProductBarcodes_OneActivePrimary")
                .IsUnique()
                .HasFilter(
                    "[IsPrimary] = 1 AND [IsActive] = 1");


            // Loại mã vạch: EAN-13, UPC-A...
            builder.Property(x => x.BarcodeType)
                .IsRequired()
                .HasMaxLength(30);

            // Mã vạch chính
            builder.Property(x => x.IsPrimary)
                .HasDefaultValue(false);

            // Trạng thái hoạt động
            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Quan hệ ProductBarcodes → Products
            builder.HasOne(x => x.Product)
                .WithMany(x => x.ProductBarcodes)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
