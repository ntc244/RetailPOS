using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;

namespace RetailPOS.Infrastructure.Persistence.Configurations;

public sealed class StocktakeConfiguration : IEntityTypeConfiguration<Stocktake>
{
    public void Configure(EntityTypeBuilder<Stocktake> builder)
    {
        builder.ToTable("Stocktakes");

        builder.HasKey(x => x.StocktakeId);

        builder.Property(x => x.StocktakeNumber)
            .HasMaxLength(40)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Notes)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .IsRowVersion()
            .IsRequired();

        builder.HasIndex(x => new { x.StoreId, x.StocktakeNumber })
            .IsUnique()
            .HasDatabaseName("UX_Stocktakes_StoreId_StocktakeNumber");

        builder.HasIndex(x => new { x.StoreId, x.Status, x.CreatedAt })
            .HasDatabaseName("IX_Stocktakes_StoreId_Status_CreatedAt");

        builder.HasOne(x => x.Store)
            .WithMany()
            .HasForeignKey(x => x.StoreId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Items)
            .WithOne(x => x.Stocktake)
            .HasForeignKey(x => x.StocktakeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}