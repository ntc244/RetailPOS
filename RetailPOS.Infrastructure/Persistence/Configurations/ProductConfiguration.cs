using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class ProductConfiguration
    : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder.ToTable("Products");

            // Primary Key
            builder.HasKey(x => x.ProductId);

            // SKU - Mã sản phẩm nội bộ
            builder.Property(x => x.SKU)
                .IsRequired()
                .HasMaxLength(60);

            builder.HasIndex(x => x.SKU)
                .IsUnique();

            // Tên sản phẩm
            builder.Property(x => x.ProductName)
                .IsRequired()
                .HasMaxLength(200);

            // Đơn vị tính
            builder.Property(x => x.UnitName)
                .IsRequired()
                .HasMaxLength(30);

            // Trạng thái hoạt động
            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Thời gian tạo và cập nhật
            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.UpdatedAt)
                .HasColumnType("datetimeoffset");

            // Quan hệ Products → Categories
            builder.HasOne(x => x.Category)
                .WithMany(x => x.Products)
                .HasForeignKey(x => x.CategoryId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
