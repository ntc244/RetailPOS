using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class InventoryReceiptService : IInventoryReceiptService
{
    private const decimal MaxQuantity = 99999999999999.9999m;

    private readonly RetailPosDbContext _db;

    public InventoryReceiptService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<ReceiptStockResult> ReceiveAsync(
        string storeCode,
        int userId,
        ReceiptStockRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Validate before opening the transaction.
        if (request is null ||
            request.ProductId <= 0 ||
            request.Quantity <= 0m ||
            request.Quantity > MaxQuantity ||
            decimal.Round(request.Quantity, 4) != request.Quantity ||
            string.IsNullOrWhiteSpace(request.MovementRequestId) ||
            string.IsNullOrWhiteSpace(storeCode))
        {
            return new(ReceiptStockStatus.InvalidRequest);
        }

        string requestId = request.MovementRequestId.Trim();
        string? reason = request.Reason?.Trim();
        decimal quantity = request.Quantity;

        if (requestId.Length > 100 || (reason?.Length ?? 0) > 500)
            return new(ReceiptStockStatus.InvalidRequest);

        if (request.SupplierId.HasValue && request.SupplierId.Value <= 0)
            return new(ReceiptStockStatus.InvalidRequest);

        // SQL Server's ExecutionStrategy retries transient failures, including
        // deadlock 1205 when configured in Program.cs.
        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<ReceiptStockResult>(async () =>
        {
            // Important: the whole transaction is inside the retry delegate.
            _db.ChangeTracker.Clear();

            try
            {
                await using var transaction =
                    await _db.Database.BeginTransactionAsync(
                        IsolationLevel.ReadCommitted, cancellationToken);

                var store = await _db.Stores.AsNoTracking()
                    .SingleOrDefaultAsync(
                        s => s.StoreCode == storeCode && s.IsActive,
                        cancellationToken);

                if (store is null)
                    return new(ReceiptStockStatus.StoreNotFound);

                bool allowed = await (
                    from access in _db.UserStoreRoles.AsNoTracking()
                    join user in _db.Users.AsNoTracking()
                        on access.UserId equals user.UserId
                    join role in _db.Roles.AsNoTracking()
                        on access.RoleId equals role.RoleId
                    where access.UserId == userId &&
                          access.StoreId == store.StoreId &&
                          user.IsActive && role.IsActive &&
                          (role.RoleCode == "ADMIN" ||
                           role.RoleCode == "MANAGER")
                    select access.UserStoreRoleId
                ).AnyAsync(cancellationToken);

                if (!allowed)
                    return new(ReceiptStockStatus.Forbidden);

                // Serialize receipts for this store + product. This lock works
                // even when an InventoryBalance row does not exist yet.
                // All requests handled by this service acquire it BEFORE
                // checking idempotency or reading/creating the balance.
                string lockResource =
                    $"RetailPOS:Inventory:{store.StoreId}:{request.ProductId}";

                await _db.Database.ExecuteSqlInterpolatedAsync(
                    $@"DECLARE @lockResult int;
                       EXEC @lockResult = sys.sp_getapplock
                            @Resource = {lockResource},
                            @LockMode = 'Exclusive',
                            @LockOwner = 'Transaction',
                            @LockTimeout = 15000;
                       IF @lockResult < 0
                           THROW 51001, 'Could not acquire inventory lock.', 1;",
                    cancellationToken);

                // Must run AFTER the lock, and on every ExecutionStrategy retry.
                // Handles replay after an uncertain commit without adding stock twice.
                var alreadyProcessed = await FindExistingReceiptAsync(
                    storeCode, request.ProductId, userId,
                    quantity, reason, requestId, cancellationToken);

                if (alreadyProcessed is not null)
                    return alreadyProcessed;

                bool productAvailable = await _db.ProductPrices
                    .AsNoTracking()
                    .AnyAsync(
                        p => p.StoreId == store.StoreId &&
                             p.ProductId == request.ProductId &&
                             p.IsActive && p.Product.IsActive,
                        cancellationToken);

                if (!productAvailable)
                    return new(ReceiptStockStatus.ProductNotAvailable);

                if (request.SupplierId.HasValue)
                {
                    bool supplierValid = await _db.Suppliers
                        .AsNoTracking()
                        .AnyAsync(
                            s => s.SupplierId == request.SupplierId.Value && s.IsActive,
                            cancellationToken);

                    if (!supplierValid)
                        return new(
                            ReceiptStockStatus.InvalidRequest,
                            Message: "Supplier is not found or inactive.");
                }

                var currentBalance = await _db.InventoryBalances
                    .AsNoTracking()
                    .Where(b => b.StoreId == store.StoreId &&
                                b.ProductId == request.ProductId)
                    .Select(b => new
                    {
                        b.InventoryBalanceId,
                        b.QuantityOnHand
                    })
                    .SingleOrDefaultAsync(cancellationToken);

                DateTimeOffset now = DateTimeOffset.UtcNow;
                int inventoryBalanceId;

                if (currentBalance is null)
                {
                    // The application lock prevents another request using this
                    // service from inserting the same store/product concurrently.
                    var balance = new InventoryBalance
                    {
                        StoreId = store.StoreId,
                        ProductId = request.ProductId,
                        QuantityOnHand = quantity,
                        UpdatedAt = now
                    };

                    _db.InventoryBalances.Add(balance);
                    await _db.SaveChangesAsync(cancellationToken);
                    inventoryBalanceId = balance.InventoryBalanceId;
                }
                else
                {
                    inventoryBalanceId = currentBalance.InventoryBalanceId;

                    // Atomic increment + overflow guard at database level.
                    int affectedRows = await _db.InventoryBalances
                        .Where(b =>
                            b.InventoryBalanceId == inventoryBalanceId &&
                            b.QuantityOnHand <= MaxQuantity - quantity)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    b => b.QuantityOnHand,
                                    b => b.QuantityOnHand + quantity)
                                .SetProperty(b => b.UpdatedAt, now),
                            cancellationToken);

                    if (affectedRows != 1)
                        return new(
                            ReceiptStockStatus.Conflict,
                            Message: "Inventory update conflict or quantity limit exceeded.");
                }

                // Read back inside the same transaction, after the write.
                decimal newQuantity = await _db.InventoryBalances
                    .AsNoTracking()
                    .Where(b => b.InventoryBalanceId == inventoryBalanceId)
                    .Select(b => b.QuantityOnHand)
                    .SingleAsync(cancellationToken);

                decimal previousQuantity = newQuantity - quantity;

                var movement = new StockMovement
                {
                    InventoryBalanceId = inventoryBalanceId,
                    MovementType = "RECEIPT",
                    QuantityChange = quantity,
                    SourceType = "RECEIPT",
                    MovementRequestId = requestId,
                    Reason = reason,
                    CreatedAt = now,
                    PerformedByUserId = userId
                };

                _db.StockMovements.Add(movement);
                await _db.SaveChangesAsync(cancellationToken);

                // The balance update and movement insert commit together.
                await transaction.CommitAsync(cancellationToken);

                return new(
                    ReceiptStockStatus.Created,
                    new ReceiptStockResponseDto
                    {
                        InventoryBalanceId = inventoryBalanceId,
                        StockMovementId = movement.StockMovementId,
                        StoreCode = store.StoreCode,
                        ProductId = request.ProductId,
                        PreviousQuantity = previousQuantity,
                        ReceivedQuantity = quantity,
                        NewQuantity = newQuantity,
                        MovementRequestId = requestId,
                        CreatedAt = now
                    });
            }
            catch (DbUpdateConcurrencyException)
            {
                _db.ChangeTracker.Clear();
                return new(
                    ReceiptStockStatus.Conflict,
                    Message: "Concurrent inventory update.");
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sql &&
                      IsUniqueViolation(sql))
            {
                // The transaction has been disposed/rolled back. The database
                // unique indexes remain the final protection for other writers.
                _db.ChangeTracker.Clear();

                return await FindExistingReceiptAsync(
                    storeCode, request.ProductId, userId,
                    quantity, reason, requestId, cancellationToken)
                    ?? new ReceiptStockResult(
                        ReceiptStockStatus.Conflict,
                        Message: "Inventory unique constraint conflict.");
            }
            catch (SqlException ex) when (IsUniqueViolation(ex))
            {
                _db.ChangeTracker.Clear();

                return await FindExistingReceiptAsync(
                    storeCode, request.ProductId, userId,
                    quantity, reason, requestId, cancellationToken)
                    ?? new ReceiptStockResult(
                        ReceiptStockStatus.Conflict,
                        Message: "Inventory unique constraint conflict.");
            }
            catch (SqlException ex) when (ex.Number == 51001)
            {
                // sp_getapplock timed out or could not acquire the lock.
                _db.ChangeTracker.Clear();
                return new(
                    ReceiptStockStatus.Conflict,
                    Message: "Inventory is busy. Please retry the request.");
            }
        });
    }

    // Returns null if the request ID is not present. If it exists, returns
    // AlreadyProcessed only if ALL business-relevant fields are identical.
    private async Task<ReceiptStockResult?> FindExistingReceiptAsync(
        string expectedStoreCode,
        int productId,
        int userId,
        decimal quantity,
        string? reason,
        string requestId,
        CancellationToken cancellationToken)
    {
        var saved = await (
            from m in _db.StockMovements.AsNoTracking()
            join b in _db.InventoryBalances.AsNoTracking()
                on m.InventoryBalanceId equals b.InventoryBalanceId
            join s in _db.Stores.AsNoTracking()
                on b.StoreId equals s.StoreId
            where m.MovementRequestId == requestId
            select new
            {
                m.StockMovementId,
                m.MovementType,
                m.SourceType,
                m.QuantityChange,
                m.Reason,
                m.PerformedByUserId,
                s.StoreCode,
                b.ProductId
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (saved is null)
            return null;

        bool sameRequest =
            saved.StoreCode == expectedStoreCode &&
            saved.ProductId == productId &&
            saved.MovementType == "RECEIPT" &&
            saved.SourceType == "RECEIPT" &&
            saved.QuantityChange == quantity &&
            saved.PerformedByUserId == userId &&
            (saved.Reason ?? "") == (reason ?? "");

        if (!sameRequest)
        {
            return new(
                ReceiptStockStatus.Conflict,
                Message: "MovementRequestId belongs to another request.");
        }

        return new(
            ReceiptStockStatus.AlreadyProcessed,
            ExistingMovementId: saved.StockMovementId,
            Message: "Receipt already processed.");
    }

    private static bool IsUniqueViolation(SqlException exception) =>
        exception.Errors.Cast<SqlError>()
            .Any(error => error.Number is 2601 or 2627);
}
