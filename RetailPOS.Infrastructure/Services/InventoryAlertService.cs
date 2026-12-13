using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class InventoryAlertService : IInventoryAlertService
{
    private const decimal DefaultLowStockThreshold = 10m;
    private const decimal MaxThreshold = 999999999m;

    private readonly RetailPosDbContext _db;

    public InventoryAlertService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, InventoryAlertsResponseDto? Data)> GetAlertsAsync(
        string storeCode,
        int userId,
        decimal? threshold = null,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid inventory alert query.", null);
        }

        decimal effectiveThreshold = threshold ?? DefaultLowStockThreshold;
        if (effectiveThreshold < 0m || effectiveThreshold > MaxThreshold)
        {
            return (false, "BAD_REQUEST", "Threshold must be between 0 and 999,999,999.", null);
        }

        string? normalizedStatus = string.IsNullOrWhiteSpace(status)
            ? null
            : status.Trim().ToUpperInvariant();

        if (normalizedStatus is not null &&
            normalizedStatus is not ("OUT_OF_STOCK" or "LOW_STOCK"))
        {
            return (false, "BAD_REQUEST", "Status must be OUT_OF_STOCK or LOW_STOCK.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool hasAccess = await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && access.StoreId == store.StoreId
                  && user.IsActive
                  && role.IsActive
                  && (role.RoleCode == "ADMIN" ||
                      role.RoleCode == "MANAGER" ||
                      role.RoleCode == "CASHIER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!hasAccess)
        {
            return (false, "FORBIDDEN", "You do not have access to this store.", null);
        }

        var rows = await (
            from p in _db.Products.AsNoTracking()
            where p.IsActive
            join b in _db.InventoryBalances.AsNoTracking()
                .Where(x => x.StoreId == store.StoreId)
                on p.ProductId equals b.ProductId into balanceGroup
            from b in balanceGroup.DefaultIfEmpty()
            select new
            {
                p.ProductId,
                p.SKU,
                p.ProductName,
                CategoryName = p.Category != null ? p.Category.CategoryName : null,
                UnitName = string.Empty,
                QuantityOnHand = b != null ? b.QuantityOnHand : 0m
            }
        ).ToListAsync(cancellationToken);

        var alertItems = rows
            .Where(x => x.QuantityOnHand <= effectiveThreshold)
            .Select(x =>
            {
                string alertStatus = x.QuantityOnHand <= 0m ? "OUT_OF_STOCK" : "LOW_STOCK";
                decimal targetStock = effectiveThreshold > 0m ? effectiveThreshold : 10m;
                decimal suggestedQty = Math.Max(0m, targetStock - Math.Max(0m, x.QuantityOnHand));

                return new InventoryAlertItemDto
                {
                    ProductId = x.ProductId,
                    SKU = x.SKU,
                    ProductName = x.ProductName,
                    CategoryName = x.CategoryName,
                    UnitName = x.UnitName,
                    QuantityOnHand = x.QuantityOnHand,
                    LowStockThreshold = effectiveThreshold,
                    SuggestedReorderQuantity = suggestedQty,
                    AlertStatus = alertStatus
                };
            })
            .ToList();

        int outOfStockCount = alertItems.Count(i => i.AlertStatus == "OUT_OF_STOCK");
        int lowStockCount = alertItems.Count(i => i.AlertStatus == "LOW_STOCK");

        var filteredItems = normalizedStatus is null
            ? alertItems
            : alertItems.Where(i => i.AlertStatus == normalizedStatus).ToList();

        var orderedItems = filteredItems
            .OrderBy(i => i.AlertStatus == "OUT_OF_STOCK" ? 0 : 1)
            .ThenBy(i => i.QuantityOnHand)
            .ThenBy(i => i.ProductName)
            .ToList();

        return (true, "OK", null, new InventoryAlertsResponseDto
        {
            StoreCode = store.StoreCode,
            LowStockThreshold = effectiveThreshold,
            TotalAlertCount = orderedItems.Count,
            OutOfStockCount = outOfStockCount,
            LowStockCount = lowStockCount,
            Items = orderedItems
        });
    }
}