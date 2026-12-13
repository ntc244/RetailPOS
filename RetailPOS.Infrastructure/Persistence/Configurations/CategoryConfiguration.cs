using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class CategoryConfiguration
    : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.ToTable("Categories");

            // Primary Key
            builder.HasKey(x => x.CategoryId);

            // Mã danh mục
            builder.Property(x => x.CategoryCode)
                .IsRequired()
                .HasMaxLength(30);

            // Không trùng mã danh mục
            builder.HasIndex(x => x.CategoryCode)
                .IsUnique();

            // Tên danh mục
            builder.Property(x => x.CategoryName)
                .IsRequired()
                .HasMaxLength(150);

            // Trạng thái hoạt động
            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Thời gian tạo và cập nhật
            builder.Property(x => x.CreatedAt)
                .HasColumnType("datetimeoffset");

            builder.Property(x => x.UpdatedAt)
                .HasColumnType("datetimeoffset");
        }
    }
}
