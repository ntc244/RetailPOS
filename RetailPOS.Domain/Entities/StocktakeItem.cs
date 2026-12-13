namespace RetailPOS.Domain.Entities;

public class StocktakeItem
{
    public int StocktakeItemId { get; set; }

    public int StocktakeId { get; set; }

    public int ProductId { get; set; }

    public int? InventoryBalanceId { get; set; }

    public decimal SystemQuantity { get; set; }

    public decimal? CountedQuantity { get; set; }

    public decimal? VarianceQuantity { get; set; }

    public string? Note { get; set; }

    // Navigation Properties
    public Stocktake Stocktake { get; set; } = null!;

    public Product Product { get; set; } = null!;

    public InventoryBalance? InventoryBalance { get; set; }
}