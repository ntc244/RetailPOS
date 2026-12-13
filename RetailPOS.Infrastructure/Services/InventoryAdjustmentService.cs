using System.Data;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class InventoryAdjustmentService : IInventoryAdjustmentService
{
    private const decimal MaxQuantity = 99999999999999.9999m;

    private static readonly HashSet<string> AllowedAdjustmentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "DAMAGED",
        "LOST",
        "EXPIRED",
        "CORRECTION",
        "ADJUSTMENT"
    };

    private readonly RetailPosDbContext _db;
    private readonly IAuditLogWriter _auditLogWriter;

    public InventoryAdjustmentService(
        RetailPosDbContext db,
        IAuditLogWriter auditLogWriter)
    {
        _db = db;
        _auditLogWriter = auditLogWriter;
    }

    public async Task<InventoryAdjustmentResult> AdjustAsync(
        string storeCode,
        int userId,
        AdjustInventoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0 || request is null)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "Invalid inventory adjustment request.");
        }

        if (request.ProductId <= 0)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "ProductId must be greater than zero.");
        }

        string normalizedType = (request.AdjustmentType ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedType) || !AllowedAdjustmentTypes.Contains(normalizedType))
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "Unsupported AdjustmentType. Allowed: DAMAGED, LOST, EXPIRED, CORRECTION, ADJUSTMENT.");
        }

        if (request.QuantityChange == 0m ||
            Math.Abs(request.QuantityChange) > MaxQuantity ||
            decimal.Round(request.QuantityChange, 4) != request.QuantityChange)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "QuantityChange must be non-zero and within valid precision.");
        }

        string reason = (request.Reason ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "Reason is required and must be 500 characters or fewer.");
        }

        string requestId = (request.AdjustmentRequestId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(requestId) || requestId.Length > 100)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.InvalidRequest,
                Message: "AdjustmentRequestId is required and must be 100 characters or fewer.");
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.StoreNotFound,
                Message: "Store not found.");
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
                  && (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!allowed)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.Forbidden,
                Message: "Only ADMIN or MANAGER can adjust inventory.");
        }

        bool productAvailable = await _db.Products
            .AsNoTracking()
            .AnyAsync(p => p.ProductId == request.ProductId && p.IsActive, cancellationToken);

        if (!productAvailable)
        {
            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.ProductNotAvailable,
                Message: "Product is not available.");
        }

        var existingMovement = await FindExistingAdjustmentAsync(requestId, cancellationToken);
        if (existingMovement is not null)
        {
            var existingBalance = await _db.InventoryBalances
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    b => b.InventoryBalanceId == existingMovement.InventoryBalanceId &&
                         b.StoreId == store.StoreId &&
                         b.ProductId == request.ProductId,
                    cancellationToken);

            if (existingBalance is not null &&
                existingMovement.MovementType == normalizedType &&
                existingMovement.QuantityChange == request.QuantityChange &&
                string.Equals(existingMovement.Reason, reason, StringComparison.Ordinal))
            {
                return new InventoryAdjustmentResult(
                    InventoryAdjustmentStatus.AlreadyProcessed,
                    ExistingMovementId: existingMovement.StockMovementId,
                    Message: "Adjustment already processed.");
            }

            return new InventoryAdjustmentResult(
                InventoryAdjustmentStatus.Conflict,
                Message: "AdjustmentRequestId already exists with different payload.");
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            DateTimeOffset now = DateTimeOffset.UtcNow;

            await using var transaction = await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

            try
            {
                var recheck = await FindExistingAdjustmentAsync(requestId, cancellationToken);
                if (recheck is not null)
                {
                    if (recheck.MovementType == normalizedType &&
                        recheck.QuantityChange == request.QuantityChange &&
                        string.Equals(recheck.Reason, reason, StringComparison.Ordinal))
                    {
                        return new InventoryAdjustmentResult(
                            InventoryAdjustmentStatus.AlreadyProcessed,
                            ExistingMovementId: recheck.StockMovementId,
                            Message: "Adjustment already processed.");
                    }

                    return new InventoryAdjustmentResult(
                        InventoryAdjustmentStatus.Conflict,
                        Message: "AdjustmentRequestId already exists with different payload.");
                }

                var balance = await _db.InventoryBalances
                    .SingleOrDefaultAsync(
                        b => b.StoreId == store.StoreId && b.ProductId == request.ProductId,
                        cancellationToken);

                decimal previousQty = balance?.QuantityOnHand ?? 0m;
                decimal newQty = previousQty + request.QuantityChange;

                if (newQty < 0m)
                {
                    return new InventoryAdjustmentResult(
                        InventoryAdjustmentStatus.InsufficientStock,
                        Message: $"Insufficient stock for adjustment. Current on-hand: {previousQty}.");
                }

                if (newQty > MaxQuantity)
                {
                    return new InventoryAdjustmentResult(
                        InventoryAdjustmentStatus.InvalidRequest,
                        Message: "Resulting quantity exceeds maximum allowed value.");
                }

                if (balance is null)
                {
                    balance = new InventoryBalance
                    {
                        StoreId = store.StoreId,
                        ProductId = request.ProductId,
                        QuantityOnHand = newQty,
                        UpdatedAt = now
                    };
                    _db.InventoryBalances.Add(balance);
                    await _db.SaveChangesAsync(cancellationToken);
                }
                else
                {
                    balance.QuantityOnHand = newQty;
                    balance.UpdatedAt = now;
                }

                var movement = new StockMovement
                {
                    MovementRequestId = requestId,
                    InventoryBalanceId = balance.InventoryBalanceId,
                    MovementType = normalizedType,
                    QuantityChange = request.QuantityChange,
                    SourceType = "ADJUSTMENT",
                    SourceId = balance.InventoryBalanceId.ToString(),
                    Reason = reason,
                    CreatedAt = now,
                    PerformedByUserId = userId
                };

                _db.StockMovements.Add(movement);
                await _db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);

                await _auditLogWriter.WriteAsync(
                    storeId: store.StoreId,
                    actorUserId: userId,
                    actionCode: "INVENTORY_ADJUSTED",
                    entityType: "InventoryBalance",
                    entityId: balance.InventoryBalanceId.ToString(),
                    outcome: "SUCCESS",
                    details: new
                    {
                        StoreCode = store.StoreCode,
                        ProductId = request.ProductId,
                        AdjustmentType = normalizedType,
                        PreviousQuantity = previousQty,
                        QuantityChange = request.QuantityChange,
                        NewQuantity = newQty,
                        Reason = reason,
                        StockMovementId = movement.StockMovementId
                    },
                    cancellationToken: cancellationToken);

                return new InventoryAdjustmentResult(
                    InventoryAdjustmentStatus.Created,
                    Adjustment: new AdjustInventoryResponseDto
                    {
                        InventoryBalanceId = balance.InventoryBalanceId,
                        StockMovementId = movement.StockMovementId,
                        StoreCode = store.StoreCode,
                        ProductId = request.ProductId,
                        AdjustmentType = normalizedType,
                        PreviousQuantity = previousQty,
                        QuantityChange = request.QuantityChange,
                        NewQuantity = newQty,
                        Reason = reason,
                        AdjustmentRequestId = requestId,
                        CreatedAt = now
                    });
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
                return new InventoryAdjustmentResult(
                    InventoryAdjustmentStatus.Conflict,
                    Message: "Concurrent update conflict while adjusting inventory.");
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();

                var dup = await FindExistingAdjustmentAsync(requestId, CancellationToken.None);
                if (dup is not null)
                {
                    if (dup.MovementType == normalizedType &&
                        dup.QuantityChange == request.QuantityChange &&
                        string.Equals(dup.Reason, reason, StringComparison.Ordinal))
                    {
                        return new InventoryAdjustmentResult(
                            InventoryAdjustmentStatus.AlreadyProcessed,
                            ExistingMovementId: dup.StockMovementId,
                            Message: "Adjustment already processed.");
                    }

                    return new InventoryAdjustmentResult(
                        InventoryAdjustmentStatus.Conflict,
                        Message: "AdjustmentRequestId conflict.");
                }

                throw;
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
                throw;
            }
        });
    }

    private Task<StockMovement?> FindExistingAdjustmentAsync(
        string requestId,
        CancellationToken cancellationToken)
    {
        return (
            from m in _db.StockMovements.AsNoTracking()
            where m.MovementRequestId == requestId
            select m
        ).SingleOrDefaultAsync(cancellationToken);
    }
}