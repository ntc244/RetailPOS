using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class StoreConfiguration : IEntityTypeConfiguration<Store>
    {
        public void Configure(EntityTypeBuilder<Store> builder)
        {
            builder.ToTable("Stores");

            // Primary Key
            builder.HasKey(x => x.StoreId);

            // Mã cửa hàng
            builder.Property(x => x.StoreCode)
                .IsRequired()
                .HasMaxLength(30);

            builder.HasIndex(x => x.StoreCode)
                .IsUnique();

            // Tên cửa hàng
            builder.Property(x => x.StoreName)
                .IsRequired()
                .HasMaxLength(200);

            // Mã quốc gia: TW, VN
            builder.Property(x => x.CountryCode)
                .IsRequired()
                .HasMaxLength(2);

            // Đơn vị tiền tệ: TWD, VND
            builder.Property(x => x.CurrencyCode)
                .IsRequired()
                .HasMaxLength(3);

            // Múi giờ
            builder.Property(x => x.TimeZoneId)
                .IsRequired()
                .HasMaxLength(100);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);
        }
    }
}
