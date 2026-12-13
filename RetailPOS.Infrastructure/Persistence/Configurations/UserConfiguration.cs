using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class UserConfiguration
    : IEntityTypeConfiguration<User>
    {
        public void Configure(EntityTypeBuilder<User> builder)
        {
            builder.ToTable("Users");

            // Primary Key
            builder.HasKey(x => x.UserId);

            // Tên đăng nhập
            builder.Property(x => x.UserName)
                .IsRequired()
                .HasMaxLength(60);

            builder.HasIndex(x => x.UserName)
                .IsUnique();

            // Tên hiển thị
            builder.Property(x => x.DisplayName)
                .IsRequired()
                .HasMaxLength(150);

            // Email
            builder.Property(x => x.Email)
                .IsRequired()
                .HasMaxLength(254);

            // Mật khẩu đã được băm
            builder.Property(x => x.PasswordHash)
                .IsRequired()
                .HasMaxLength(512);

            // Trạng thái tài khoản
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
