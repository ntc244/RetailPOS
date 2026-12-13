using System.Data;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class StocktakeService : IStocktakeService
{
    private const decimal MaxQuantity = 99999999999999.9999m;

    private readonly RetailPosDbContext _db;

    public StocktakeService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateStocktakeRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid stocktake create request.", null);
        }

        string? notes = string.IsNullOrWhiteSpace(request?.Notes)
            ? null
            : request!.Notes!.Trim();

        if (notes is { Length: > 500 })
        {
            return (false, "BAD_REQUEST", "Notes must be 500 characters or fewer.", null);
        }

        var filterProductIds = request?.ProductIds?
            .Distinct()
            .ToList();

        if (filterProductIds is { Count: > 0 } && filterProductIds.Any(id => id <= 0))
        {
            return (false, "BAD_REQUEST", "ProductIds must contain positive IDs.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, userId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can create a stocktake.", null);
        }

        var balancesQuery =
            from b in _db.InventoryBalances.AsNoTracking()
            join p in _db.Products.AsNoTracking()
                on b.ProductId equals p.ProductId
            where b.StoreId == store.StoreId && p.IsActive
            select new
            {
                b.InventoryBalanceId,
                b.ProductId,
                b.QuantityOnHand,
                p.SKU,
                p.ProductName,
                p.UnitName
            };

        if (filterProductIds is { Count: > 0 })
        {
            balancesQuery = balancesQuery.Where(x => filterProductIds.Contains(x.ProductId));
        }

        var balances = await balancesQuery
            .OrderBy(x => x.ProductId)
            .ToListAsync(cancellationToken);

        if (balances.Count == 0)
        {
            return (false, "BAD_REQUEST", "No active inventory items found for stocktake.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();
                DateTimeOffset now = DateTimeOffset.UtcNow;
                string stocktakeNumber =
                    $"ST-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";

                var stocktake = new Stocktake
                {
                    StoreId = store.StoreId,
                    StocktakeNumber = stocktakeNumber,
                    Status = "DRAFT",
                    Notes = notes,
                    CreatedByUserId = userId,
                    CreatedAt = now
                };

                foreach (var b in balances)
                {
                    stocktake.Items.Add(new StocktakeItem
                    {
                        ProductId = b.ProductId,
                        InventoryBalanceId = b.InventoryBalanceId,
                        SystemQuantity = b.QuantityOnHand,
                        CountedQuantity = null,
                        VarianceQuantity = null
                    });
                }

                _db.Stocktakes.Add(stocktake);
                await _db.SaveChangesAsync(cancellationToken);

                var dto = await BuildResponseDtoAsync(stocktake.StocktakeId, store.StoreCode, cancellationToken);
                return (true, "OK", null, dto);
            });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> RecordCountsAsync(
        string storeCode,
        int stocktakeId,
        int userId,
        RecordStocktakeCountsRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) ||
            stocktakeId <= 0 ||
            userId <= 0 ||
            request is null ||
            request.Items is null ||
            request.Items.Count == 0)
        {
            return (false, "BAD_REQUEST", "Invalid stocktake count request.", null);
        }

        if (request.Items.Any(i =>
            i.ProductId <= 0 ||
            i.CountedQuantity < 0m ||
            i.CountedQuantity > MaxQuantity ||
            decimal.Round(i.CountedQuantity, 4) != i.CountedQuantity ||
            (i.Note?.Trim().Length ?? 0) > 300))
        {
            return (false, "BAD_REQUEST", "Invalid counted quantity or note.", null);
        }

        if (request.Items.GroupBy(i => i.ProductId).Any(g => g.Count() > 1))
        {
            return (false, "BAD_REQUEST", "Duplicate products in count request.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, userId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can record stocktake counts.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();

                var stocktake = await _db.Stocktakes
                    .Include(x => x.Items)
                    .SingleOrDefaultAsync(
                        x => x.StocktakeId == stocktakeId && x.StoreId == store.StoreId,
                        cancellationToken);

                if (stocktake is null)
                {
                    return (false, "NOT_FOUND", "Stocktake not found.", null);
                }

                if (stocktake.Status != "DRAFT" && stocktake.Status != "SUBMITTED")
                {
                    return (
                        false,
                        "CONFLICT",
                        $"Cannot record counts when stocktake status is {stocktake.Status}.",
                        null);
                }

                var itemMap = stocktake.Items.ToDictionary(x => x.ProductId);

                foreach (var reqItem in request.Items)
                {
                    if (!itemMap.TryGetValue(reqItem.ProductId, out var targetItem))
                    {
                        return (
                            false,
                            "BAD_REQUEST",
                            $"Product {reqItem.ProductId} does not belong to stocktake {stocktakeId}.",
                            null);
                    }

                    targetItem.CountedQuantity = reqItem.CountedQuantity;
                    targetItem.VarianceQuantity = reqItem.CountedQuantity - targetItem.SystemQuantity;
                    if (reqItem.Note is not null)
                    {
                        targetItem.Note = string.IsNullOrWhiteSpace(reqItem.Note) ? null : reqItem.Note.Trim();
                    }
                }

                await _db.SaveChangesAsync(cancellationToken);

                var dto = await BuildResponseDtoAsync(stocktake.StocktakeId, store.StoreCode, cancellationToken);
                return (true, "OK", null, dto);
            });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> ApproveAsync(
        string storeCode,
        int stocktakeId,
        int performedByUserId,
        ApproveStocktakeRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || stocktakeId <= 0 || performedByUserId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid stocktake approval request.", null);
        }

        string? approvalNote = string.IsNullOrWhiteSpace(request?.ApprovalNote)
            ? null
            : request!.ApprovalNote!.Trim();

        if (approvalNote is { Length: > 500 })
        {
            return (false, "BAD_REQUEST", "Approval note must be 500 characters or fewer.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, performedByUserId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can approve a stocktake.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();
                DateTimeOffset now = DateTimeOffset.UtcNow;

                await using var transaction = await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

                try
                {
                    var stocktake = await _db.Stocktakes
                        .Include(x => x.Items)
                        .SingleOrDefaultAsync(
                            x => x.StocktakeId == stocktakeId && x.StoreId == store.StoreId,
                            cancellationToken);

                    if (stocktake is null)
                    {
                        return (false, "NOT_FOUND", "Stocktake not found.", null);
                    }

                    if (stocktake.Status == "APPROVED")
                    {
                        return (false, "CONFLICT", "Stocktake has already been approved.", null);
                    }

                    if (stocktake.Status != "DRAFT" && stocktake.Status != "SUBMITTED")
                    {
                        return (
                            false,
                            "CONFLICT",
                            $"Stocktake status {stocktake.Status} cannot be approved.",
                            null);
                    }

                    if (stocktake.Items.Count == 0 || stocktake.Items.Any(i => !i.CountedQuantity.HasValue))
                    {
                        return (
                            false,
                            "BAD_REQUEST",
                            "All stocktake items must have CountedQuantity before approval.",
                            null);
                    }

                    foreach (var item in stocktake.Items.OrderBy(i => i.ProductId))
                    {
                        decimal countedQty = item.CountedQuantity!.Value;
                        decimal variance = countedQty - item.SystemQuantity;
                        item.VarianceQuantity = variance;

                        var balance = await _db.InventoryBalances
                            .SingleOrDefaultAsync(
                                b => b.StoreId == store.StoreId && b.ProductId == item.ProductId,
                                cancellationToken);

                        if (balance is null)
                        {
                            balance = new InventoryBalance
                            {
                                StoreId = store.StoreId,
                                ProductId = item.ProductId,
                                QuantityOnHand = countedQty,
                                UpdatedAt = now
                            };
                            _db.InventoryBalances.Add(balance);
                            await _db.SaveChangesAsync(cancellationToken);
                        }
                        else
                        {
                            balance.QuantityOnHand = countedQty;
                            balance.UpdatedAt = now;
                        }

                        item.InventoryBalanceId = balance.InventoryBalanceId;

                        if (variance != 0m)
                        {
                            string movementRequestId = $"STOCKTAKE-{stocktake.StocktakeId}-{item.StocktakeItemId}";
                            bool exists = await _db.StockMovements
                                .AsNoTracking()
                                .AnyAsync(m => m.MovementRequestId == movementRequestId, cancellationToken);

                            if (!exists)
                            {
                                _db.StockMovements.Add(new StockMovement
                                {
                                    MovementRequestId = movementRequestId,
                                    InventoryBalanceId = balance.InventoryBalanceId,
                                    MovementType = "STOCKTAKE",
                                    QuantityChange = variance,
                                    SourceType = "STOCKTAKE",
                                    SourceId = stocktake.StocktakeId.ToString(),
                                    Reason = approvalNote
                                        ?? item.Note
                                        ?? stocktake.Notes
                                        ?? $"Stocktake {stocktake.StocktakeNumber}",
                                    CreatedAt = now,
                                    PerformedByUserId = performedByUserId
                                });
                            }
                        }
                    }

                    stocktake.Status = "APPROVED";
                    stocktake.ApprovedByUserId = performedByUserId;
                    stocktake.ApprovedAt = now;
                    if (!string.IsNullOrWhiteSpace(approvalNote))
                    {
                        stocktake.Notes = string.IsNullOrWhiteSpace(stocktake.Notes)
                            ? approvalNote
                            : $"{stocktake.Notes} | Approval: {approvalNote}";
                    }

                    await _db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);

                    var dto = await BuildResponseDtoAsync(stocktake.StocktakeId, store.StoreCode, cancellationToken);
                    return (true, "OK", null, dto);
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Concurrent update conflict while approving stocktake.", null);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw;
                }
            });
    }

    private async Task<bool> HasStoreManagerRoleAsync(
        int storeId,
        int userId,
        CancellationToken cancellationToken)
    {
        return await (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && access.StoreId == storeId
                  && user.IsActive
                  && role.IsActive
                  && (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);
    }

    private async Task<StocktakeResponseDto?> BuildResponseDtoAsync(
        int stocktakeId,
        string storeCode,
        CancellationToken cancellationToken)
    {
        var st = await _db.Stocktakes
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.StocktakeId == stocktakeId, cancellationToken);

        if (st is null)
        {
            return null;
        }

        var items = await (
            from i in _db.StocktakeItems.AsNoTracking()
            join p in _db.Products.AsNoTracking()
                on i.ProductId equals p.ProductId
            where i.StocktakeId == stocktakeId
            orderby i.StocktakeItemId
            select new StocktakeItemDto
            {
                StocktakeItemId = i.StocktakeItemId,
                ProductId = i.ProductId,
                SKU = p.SKU,
                ProductName = p.ProductName,
                UnitName = p.UnitName,
                SystemQuantity = i.SystemQuantity,
                CountedQuantity = i.CountedQuantity,
                VarianceQuantity = i.VarianceQuantity,
                Note = i.Note
            }
        ).ToListAsync(cancellationToken);

        return new StocktakeResponseDto
        {
            StocktakeId = st.StocktakeId,
            StoreCode = storeCode,
            StocktakeNumber = st.StocktakeNumber,
            Status = st.Status,
            Notes = st.Notes,
            CreatedByUserId = st.CreatedByUserId,
            CreatedAt = st.CreatedAt,
            ApprovedByUserId = st.ApprovedByUserId,
            ApprovedAt = st.ApprovedAt,
            Items = items
        };
    }
}