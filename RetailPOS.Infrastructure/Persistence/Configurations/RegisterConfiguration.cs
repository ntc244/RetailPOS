using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class RegisterConfiguration : IEntityTypeConfiguration<Register>
    {
        public void Configure(EntityTypeBuilder<Register> builder)
        {
            builder.ToTable("Registers");

            // Primary Key
            builder.HasKey(x => x.RegisterId);

            // Mã quầy thu ngân
            builder.Property(x => x.RegisterCode)
                .IsRequired()
                .HasMaxLength(30);

            // Tên quầy
            builder.Property(x => x.RegisterName)
                .IsRequired()
                .HasMaxLength(150);

            builder.Property(x => x.IsActive)
                .HasDefaultValue(true);

            // Không trùng mã quầy trong cùng cửa hàng
            builder.HasIndex(x => new
            {
                x.StoreId,
                x.RegisterCode
            }).IsUnique();

            // Quan hệ Registers → Stores
            builder.HasOne(x => x.Store)
                .WithMany(x => x.Registers)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
