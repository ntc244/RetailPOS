using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class StockMovementHistoryService : IStockMovementHistoryService
{
    private readonly RetailPosDbContext _db;

    public StockMovementHistoryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StockMovementHistoryResponseDto? Data)> GetHistoryAsync(
        string storeCode,
        int userId,
        StockMovementHistoryQueryDto query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0 || query is null)
        {
            return (false, "BAD_REQUEST", "Invalid movement history request.", null);
        }

        if (query.FromDate.HasValue && query.ToDate.HasValue && query.FromDate > query.ToDate)
        {
            return (false, "BAD_REQUEST", "FromDate cannot be later than ToDate.", null);
        }

        int page = query.Page < 1 ? 1 : query.Page;
        int pageSize = query.PageSize < 1 ? 20 : Math.Min(query.PageSize, 100);

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool allowed = await (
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

        if (!allowed)
        {
            return (false, "FORBIDDEN", "User does not have access to this store.", null);
        }

        var movementsQuery =
            from m in _db.StockMovements.AsNoTracking()
            join b in _db.InventoryBalances.AsNoTracking()
                on m.InventoryBalanceId equals b.InventoryBalanceId
            join p in _db.Products.AsNoTracking()
                on b.ProductId equals p.ProductId
            where b.StoreId == store.StoreId
            select new
            {
                Movement = m,
                Balance = b,
                Product = p
            };

        if (query.ProductId is > 0)
        {
            movementsQuery = movementsQuery.Where(x => x.Balance.ProductId == query.ProductId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.MovementType))
        {
            string normalizedType = query.MovementType.Trim().ToUpperInvariant();
            movementsQuery = movementsQuery.Where(x => x.Movement.MovementType == normalizedType);
        }

        if (query.PerformedByUserId is > 0)
        {
            movementsQuery = movementsQuery.Where(x => x.Movement.PerformedByUserId == query.PerformedByUserId.Value);
        }

        if (query.FromDate.HasValue)
        {
            movementsQuery = movementsQuery.Where(x => x.Movement.CreatedAt >= query.FromDate.Value);
        }

        if (query.ToDate.HasValue)
        {
            movementsQuery = movementsQuery.Where(x => x.Movement.CreatedAt <= query.ToDate.Value);
        }

        int totalCount = await movementsQuery.CountAsync(cancellationToken);

        var items = await movementsQuery
            .OrderByDescending(x => x.Movement.CreatedAt)
            .ThenByDescending(x => x.Movement.StockMovementId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new StockMovementHistoryItemDto
            {
                StockMovementId = x.Movement.StockMovementId,
                InventoryBalanceId = x.Movement.InventoryBalanceId,
                StoreCode = store.StoreCode,
                ProductId = x.Product.ProductId,
                SKU = x.Product.SKU,
                ProductName = x.Product.ProductName,
                UnitName = x.Product.UnitName,
                MovementType = x.Movement.MovementType,
                QuantityChange = x.Movement.QuantityChange,
                SourceType = x.Movement.SourceType,
                SourceId = x.Movement.SourceId,
                MovementRequestId = x.Movement.MovementRequestId,
                Reason = x.Movement.Reason,
                CreatedAt = x.Movement.CreatedAt,
                PerformedByUserId = x.Movement.PerformedByUserId
            })
            .ToListAsync(cancellationToken);

        return (
            true,
            "OK",
            null,
            new StockMovementHistoryResponseDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                Items = items
            });
    }
}