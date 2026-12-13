using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;

namespace RetailPOS.Infrastructure.Persistence.Configurations;

public sealed class StocktakeItemConfiguration : IEntityTypeConfiguration<StocktakeItem>
{
    public void Configure(EntityTypeBuilder<StocktakeItem> builder)
    {
        builder.ToTable("StocktakeItems");

        builder.HasKey(x => x.StocktakeItemId);

        builder.Property(x => x.SystemQuantity)
            .HasPrecision(18, 4)
            .IsRequired();

        builder.Property(x => x.CountedQuantity)
            .HasPrecision(18, 4);

        builder.Property(x => x.VarianceQuantity)
            .HasPrecision(18, 4);

        builder.Property(x => x.Note)
            .HasMaxLength(300);

        builder.HasIndex(x => new { x.StocktakeId, x.ProductId })
            .IsUnique()
            .HasDatabaseName("UX_StocktakeItems_StocktakeId_ProductId");

        builder.HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.InventoryBalance)
            .WithMany()
            .HasForeignKey(x => x.InventoryBalanceId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}