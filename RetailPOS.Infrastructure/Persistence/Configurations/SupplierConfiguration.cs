using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;

namespace RetailPOS.Infrastructure.Persistence.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers");

        builder.HasKey(x => x.SupplierId);

        builder.Property(x => x.SupplierCode)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.SupplierName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(x => x.ContactName)
            .HasMaxLength(150);

        builder.Property(x => x.Phone)
            .HasMaxLength(30);

        builder.Property(x => x.Email)
            .HasMaxLength(150);

        builder.Property(x => x.Address)
            .HasMaxLength(300);

        builder.Property(x => x.IsActive)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsRequired();

        builder.HasIndex(x => x.SupplierCode)
            .IsUnique()
            .HasDatabaseName("UX_Suppliers_SupplierCode");

        builder.HasIndex(x => new { x.IsActive, x.SupplierName })
            .HasDatabaseName("IX_Suppliers_IsActive_SupplierName");
    }
}