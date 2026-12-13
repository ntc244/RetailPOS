namespace RetailPOS.Domain.Entities;

public class Stocktake
{
    public int StocktakeId { get; set; }

    public int StoreId { get; set; }

    public string StocktakeNumber { get; set; } = string.Empty;

    public string Status { get; set; } = "DRAFT";

    public string? Notes { get; set; }

    public int CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public int? ApprovedByUserId { get; set; }

    public DateTimeOffset? ApprovedAt { get; set; }

    public byte[] RowVersion { get; set; } = [];

    // Navigation Properties
    public Store Store { get; set; } = null!;

    public ICollection<StocktakeItem> Items { get; set; }
        = new List<StocktakeItem>();
}