using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class ProductPriceConfiguration
    : IEntityTypeConfiguration<ProductPrice>
    {
        public void Configure(EntityTypeBuilder<ProductPrice> builder)
        {
            builder.ToTable("ProductPrices", table =>
            {
                table.HasCheckConstraint(
                    "CK_ProductPrices_SellingPrice",
                    "[SellingPrice] >= 0");
            });


            // Primary Key
            builder.HasKey(x => x.ProductPriceId);

            // Giá bán
            builder.Property(x => x.SellingPrice)
                .HasPrecision(18, 4)
                .IsRequired();

            // Trạng thái hoạt động
            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Thời gian tạo và cập nhật
            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.UpdatedAt)
                .HasColumnType("datetimeoffset");

            // Kiểm soát cập nhật đồng thời
            builder.Property(x => x.RowVersion)
                .IsRowVersion();

            // Một giá bán cho mỗi sản phẩm tại mỗi cửa hàng
            builder.HasIndex(x => new
            {
                x.StoreId,
                x.ProductId
            }).IsUnique();

            // Quan hệ ProductPrices → Stores
            builder.HasOne(x => x.Store)
                .WithMany(x => x.ProductPrices)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            // Quan hệ ProductPrices → Products
            builder.HasOne(x => x.Product)
                .WithMany(x => x.ProductPrices)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
