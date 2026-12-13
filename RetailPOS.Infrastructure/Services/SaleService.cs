using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Sales.DTOs;
using RetailPOS.Application.Sales.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class SaleService : ISaleService
{
    private readonly RetailPosDbContext _db;
    private readonly IAuditLogWriter _auditLogWriter;

    public SaleService(
        RetailPosDbContext db,
        IAuditLogWriter auditLogWriter)
    {
        _db = db;
        _auditLogWriter = auditLogWriter;
    }

    public async Task<CreateSaleResult> CreateAsync(
        string storeCode,
        string registerCode,
        long cashierShiftId,
        int createdByUserId,
        CreateSaleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra request
        if (request == null ||
            request.CheckoutRequestId == Guid.Empty ||
            request.Items == null ||
            request.Items.Count == 0)
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Invalid checkout request.");
        }

        if (request.Items.Any(x =>
            x.ProductId <= 0 ||
            x.Quantity <= 0m ||
            x.Quantity > 999999m))
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Invalid product or quantity.");
        }

        if (request.Items
            .GroupBy(x => x.ProductId)
            .Any(g => g.Count() > 1))
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Duplicate products in cart.");
        }

        // Kiểm tra số tiền khách đưa
        if (request.CashTendered is not decimal cashTendered ||
            cashTendered < 0m ||
            cashTendered > 99999999999999m)
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Invalid cash tendered amount.");
        }

        // 2. Tìm cửa hàng
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (store == null)
        {
            return new(CreateSaleStatus.StoreNotFound);
        }

        // 3. Tìm quầy thu ngân
        var register = await _db.Registers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreId == store.StoreId &&
                     x.RegisterCode == registerCode &&
                     x.IsActive,
                cancellationToken);

        if (register == null)
        {
            return new(CreateSaleStatus.RegisterNotFound);
        }

        // 4. Kiểm tra ca thu ngân
        var shift = await _db.CashierShifts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.CashierShiftId == cashierShiftId &&
                     x.StoreId == store.StoreId &&
                     x.RegisterId == register.RegisterId,
                cancellationToken);

        if (shift == null)
        {
            return new(CreateSaleStatus.ShiftNotOpen);
        }

        // 5. Kiểm tra quyền nhân viên hiện tại
        var hasPermission = await (
            from a in _db.UserStoreRoles.AsNoTracking()
            join u in _db.Users.AsNoTracking()
                on a.UserId equals u.UserId
            join r in _db.Roles.AsNoTracking()
                on a.RoleId equals r.RoleId
            where a.UserId == createdByUserId
                && a.StoreId == store.StoreId
                && u.IsActive
                && r.IsActive
                && (
                    r.RoleCode == "ADMIN" ||
                    r.RoleCode == "MANAGER" ||
                    r.RoleCode == "CASHIER"
                )
            select a.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!hasPermission)
        {
            return new(CreateSaleStatus.Forbidden);
        }

        // Kiểm tra yêu cầu thanh toán đã xử lý hay chưa
        string checkoutKey =
            request.CheckoutRequestId.ToString("D");

        var previousResult = await FindExistingSaleAsync(
            checkoutKey,
            store.StoreId,
            register.RegisterId,
            shift.CashierShiftId,
            createdByUserId,
            request,
            storeCode,
            registerCode,
            cancellationToken);

        if (previousResult != null)
        {
            return previousResult;
        }

        // Giao dịch mới bắt buộc phải có ca OPEN
        if (shift.ShiftStatus != "OPEN")
        {
            return new(CreateSaleStatus.ShiftNotOpen);
        }

        var pricedItems = new List<CreateSaleItemResponseDto>();

        decimal subtotal = 0m;

        // 6. Kiểm tra từng sản phẩm trong giỏ hàng
        foreach (var item in request.Items)
        {
            var product = await _db.Products
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.ProductId == item.ProductId &&
                         x.IsActive,
                    cancellationToken);

            if (product == null)
            {
                return new(
                    CreateSaleStatus.ProductNotSellable,
                    Message: $"Product {item.ProductId} is unavailable.");
            }

            // Giá bán phải thuộc đúng cửa hàng
            var price = await _db.ProductPrices
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.StoreId == store.StoreId &&
                         x.ProductId == item.ProductId &&
                         x.IsActive,
                    cancellationToken);

            if (price == null || price.SellingPrice < 0m)
            {
                return new(
                    CreateSaleStatus.ProductNotSellable,
                    Message: $"No valid price for product {item.ProductId}.");
            }

            // Tồn kho phải thuộc đúng cửa hàng
            var inventory = await _db.InventoryBalances
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.StoreId == store.StoreId &&
                         x.ProductId == item.ProductId,
                    cancellationToken);

            if (inventory == null ||
                inventory.QuantityOnHand < item.Quantity)
            {
                return new(
                    CreateSaleStatus.InsufficientStock,
                    Message: $"Insufficient stock for product {item.ProductId}.");
            }

            // 7. Tính thành tiền bằng giá từ database
            decimal lineTotal;

            try
            {
                lineTotal = decimal.Round(
                    checked(price.SellingPrice * item.Quantity),
                    2,
                    MidpointRounding.AwayFromZero);

                subtotal = checked(subtotal + lineTotal);
            }
            catch (OverflowException)
            {
                return new(
                    CreateSaleStatus.InvalidRequest,
                    Message: "Sale amount exceeds supported range.");
            }

            // 8. Chuẩn bị dữ liệu dòng hóa đơn
            pricedItems.Add(new CreateSaleItemResponseDto
            {
                ProductId = product.ProductId,
                SKU = product.SKU,
                ProductName = product.ProductName,
                UnitName = product.UnitName,
                Quantity = item.Quantity,
                UnitPrice = price.SellingPrice,
                DiscountAmount = 0m,
                TaxAmount = 0m,
                LineTotal = lineTotal
            });
        }

        // 9. Tổng tiền tạm tính từ các dòng sản phẩm
        decimal discountTotal = decimal.Round(
            request.DiscountTotal,
            2,
            MidpointRounding.AwayFromZero);

        if (discountTotal < 0m || discountTotal > subtotal)
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Discount total must be between 0 and subtotal.");
        }

        decimal taxTotal = 0m;

        decimal grandTotal =
            subtotal - discountTotal + taxTotal;

        // Tiền khách đưa phải đủ thanh toán
        if (cashTendered < grandTotal)
        {
            return new(
                CreateSaleStatus.InvalidRequest,
                Message: "Cash tendered is less than grand total.");
        }

        // Backend tự tính tiền thối lại
        decimal changeGiven = cashTendered - grandTotal;

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();

            // 10. Chuẩn bị mã giao dịch
            var now = DateTimeOffset.UtcNow;

            string saleNumber =
                $"S-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..8]}";

            // 11. Chuẩn bị hóa đơn bán hàng
            var sale = new Sale
            {
                StoreId = store.StoreId,
                RegisterId = register.RegisterId,
                CashierShiftId = shift.CashierShiftId,

                SaleNumber = saleNumber,
                CheckoutRequestId = checkoutKey,

                SoldAt = now,
                CurrencyCode = store.CurrencyCode,

                Subtotal = subtotal,
                DiscountTotal = discountTotal,
                TaxTotal = taxTotal,
                GrandTotal = grandTotal,

                SaleStatus = "COMPLETED",

                CreatedByUserId = createdByUserId,
                CreatedAt = now
            };

            // 12. Chuẩn bị thanh toán tiền mặt
            var payment = new Payment
            {
                Sale = sale,

                PaymentMethod = "CASH",
                PaymentStatus = "CONFIRMED",

                PaymentRequestId = $"CASH-{checkoutKey}",

                Amount = grandTotal,
                CashTendered = cashTendered,
                ChangeGiven = changeGiven,

                ConfirmedAt = now,
                ConfirmedByUserId = createdByUserId,
                CreatedAt = now
            };

            // Kiểm tra UnitCostAtSale phải cho phép NULL
            var costProperty = _db.Model
                .FindEntityType(typeof(SaleItem))
                ?.FindProperty("UnitCostAtSale");

            if (costProperty?.IsNullable != true)
            {
                throw new InvalidOperationException(
                    "UnitCostAtSale must allow NULL until " +
                    "the inventory costing module is implemented.");
            }

            // Tất cả thao tác ghi nằm trong một transaction
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

            try
            {
                // 1. Khóa ca bằng UPDATE có điều kiện
                int shiftRows = await _db.CashierShifts
                    .Where(x =>
                        x.CashierShiftId == shift.CashierShiftId &&
                        x.StoreId == store.StoreId &&
                        x.RegisterId == register.RegisterId &&
                        x.ShiftStatus == "OPEN")
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            x => x.ShiftStatus,
                            x => x.ShiftStatus),
                        cancellationToken);

                if (shiftRows != 1)
                {
                    return new(CreateSaleStatus.ShiftNotOpen);
                }

                // 2. Kiểm tra lại CheckoutRequestId
                var existingInsideTransaction =
                    await FindExistingSaleAsync(
                        checkoutKey,
                        store.StoreId,
                        register.RegisterId,
                        shift.CashierShiftId,
                        createdByUserId,
                        request,
                        storeCode,
                        registerCode,
                        cancellationToken);

                if (existingInsideTransaction != null)
                {
                    return existingInsideTransaction;
                }

                // 3. Kiểm tra lại trạng thái sản phẩm và giá bán trong transaction
                foreach (var item in pricedItems)
                {
                    bool isProductActive = await _db.Products
                        .AsNoTracking()
                        .Where(x => x.ProductId == item.ProductId)
                        .Select(x => x.IsActive)
                        .SingleOrDefaultAsync(cancellationToken);

                    if (!isProductActive)
                    {
                        return new(
                            CreateSaleStatus.ProductNotSellable,
                            Message: $"Product {item.ProductId} is inactive.");
                    }

                    decimal? currentPrice = await _db.ProductPrices
                        .AsNoTracking()
                        .Where(x =>
                            x.StoreId == store.StoreId &&
                            x.ProductId == item.ProductId &&
                            x.IsActive)
                        .Select(x => (decimal?)x.SellingPrice)
                        .SingleOrDefaultAsync(cancellationToken);

                    if (currentPrice == null ||
                        currentPrice.Value != item.UnitPrice)
                    {
                        return new(
                            CreateSaleStatus.Conflict,
                            Message: "Product price changed. " +
                                     "Please refresh the cart.");
                    }
                }

                // 4. Trừ kho có điều kiện, theo ProductId tăng dần
                var deductedInventories =
                    new List<(int InventoryBalanceId, decimal Quantity)>();

                foreach (var item in request.Items
                    .OrderBy(x => x.ProductId))
                {
                    int? inventoryId = await _db.InventoryBalances
                        .AsNoTracking()
                        .Where(x =>
                            x.StoreId == store.StoreId &&
                            x.ProductId == item.ProductId)
                        .Select(x => (int?)x.InventoryBalanceId)
                        .SingleOrDefaultAsync(cancellationToken);

                    if (inventoryId == null)
                    {
                        return new(
                            CreateSaleStatus.InsufficientStock,
                            Message: "Inventory record was not found.");
                    }

                    int updatedRows = await _db.InventoryBalances
                        .Where(x =>
                            x.InventoryBalanceId == inventoryId.Value &&
                            x.QuantityOnHand >= item.Quantity)
                        .ExecuteUpdateAsync(
                            setters => setters
                                .SetProperty(
                                    x => x.QuantityOnHand,
                                    x => x.QuantityOnHand - item.Quantity)
                                .SetProperty(
                                    x => x.UpdatedAt,
                                    now),
                            cancellationToken);

                    if (updatedRows != 1)
                    {
                        return new(
                            CreateSaleStatus.InsufficientStock,
                            Message: $"Insufficient stock for product {item.ProductId}.");
                    }

                    deductedInventories.Add((
                        inventoryId.Value,
                        item.Quantity));
                }

                // 5. Lưu hóa đơn trước để nhận SaleId
                _db.Sales.Add(sale);
                await _db.SaveChangesAsync(cancellationToken);

                // 6. Tạo từng dòng hóa đơn
                int lineNumber = 1;

                foreach (var item in pricedItems)
                {
                    _db.SaleItems.Add(new SaleItem
                    {
                        SaleId = sale.SaleId,
                        ProductId = item.ProductId,
                        LineNumber = lineNumber++,
                        SKUAtSale = item.SKU,
                        ProductNameAtSale = item.ProductName,
                        UnitNameAtSale = item.UnitName,
                        Quantity = item.Quantity,
                        UnitPrice = item.UnitPrice,
                        DiscountAmount = item.DiscountAmount,
                        TaxAmount = item.TaxAmount,
                        LineTotal = item.LineTotal
                    });
                }

                // 7. Lưu thanh toán tiền mặt
                _db.Payments.Add(payment);

                // 8. Lưu lịch sử xuất kho
                foreach (var item in deductedInventories)
                {
                    _db.StockMovements.Add(new StockMovement
                    {
                        MovementRequestId = Guid.NewGuid().ToString("N"),
                        InventoryBalanceId = item.InventoryBalanceId,
                        MovementType = "SALE",
                        QuantityChange = -item.Quantity,
                        SourceType = "SALE",
                        SourceId = sale.SaleId.ToString(),
                        Reason = "Retail POS checkout",
                        CreatedAt = now,
                        PerformedByUserId = createdByUserId
                    });
                }

                // 9. Lưu các bản ghi liên quan
                await _db.SaveChangesAsync(cancellationToken);

                // 10. Chỉ COMMIT khi tất cả thành công
                await transaction.CommitAsync(cancellationToken);

                var response = new CreateSaleResponseDto
                {
                    SaleId = sale.SaleId,
                    SaleNumber = sale.SaleNumber,
                    CheckoutRequestId = request.CheckoutRequestId,
                    StoreCode = storeCode,
                    RegisterCode = registerCode,
                    CashierShiftId = shift.CashierShiftId,
                    CurrencyCode = store.CurrencyCode,
                    SoldAt = sale.SoldAt,
                    Subtotal = subtotal,
                    DiscountTotal = discountTotal,
                    TaxTotal = taxTotal,
                    GrandTotal = grandTotal,
                    SaleStatus = "COMPLETED",
                    PaymentMethod = "CASH",
                    PaymentStatus = "CONFIRMED",
                    CashTendered = cashTendered,
                    ChangeGiven = changeGiven,
                    Items = pricedItems
                };

                return new(
                    CreateSaleStatus.Success,
                    Sale: response);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sql &&
                      (sql.Number == 2601 ||
                       sql.Number == 2627 ||
                       sql.Number == 1205))
            {
                System.Diagnostics.Debug.WriteLine(
                    $"SALE SQL ERROR {sql.Number}: {sql.Message}");

                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();

                var previous = await FindExistingSaleAsync(
                    checkoutKey,
                    store.StoreId,
                    register.RegisterId,
                    shift.CashierShiftId,
                    createdByUserId,
                    request,
                    storeCode,
                    registerCode,
                    cancellationToken);

                if (previous != null)
                {
                    return previous;
                }

                return new(
                    CreateSaleStatus.Conflict,
                    Message: "Checkout conflict. Retry using " +
                             "the same CheckoutRequestId.");
            }
            catch (SqlException ex) when (ex.Number == 1205)
            {
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();

                return new(
                    CreateSaleStatus.Conflict,
                    Message: "Database concurrency conflict. " +
                             "Retry using the same CheckoutRequestId.");
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync(cancellationToken);
                _db.ChangeTracker.Clear();

                return new(
                    CreateSaleStatus.Conflict,
                    Message: "Inventory was changed by another request.");
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                _db.ChangeTracker.Clear();
                throw;
            }
        });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, VoidSaleResponseDto? Data)> VoidSaleAsync(
        string storeCode,
        int saleId,
        int performedByUserId,
        VoidSaleRequestDto? request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || saleId <= 0 || performedByUserId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid void request.", null);
        }

        string? reason = string.IsNullOrWhiteSpace(request?.Reason)
            ? null
            : request!.Reason!.Trim();

        if (reason is { Length: > 500 })
        {
            return (false, "BAD_REQUEST", "Reason must be 500 characters or fewer.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.StoreCode == storeCode && x.IsActive, cancellationToken);

        if (store == null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool canVoid = await (
            from a in _db.UserStoreRoles.AsNoTracking()
            join u in _db.Users.AsNoTracking() on a.UserId equals u.UserId
            join r in _db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            where a.UserId == performedByUserId
                  && a.StoreId == store.StoreId
                  && u.IsActive
                  && r.IsActive
                  && (r.RoleCode == "ADMIN" || r.RoleCode == "MANAGER")
            select a.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!canVoid)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can void a sale.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, VoidSaleResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();
                var now = DateTimeOffset.UtcNow;

                await using var transaction = await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

                try
                {
                    var sale = await _db.Sales
                        .Include(x => x.SaleItems)
                        .SingleOrDefaultAsync(
                            x => x.SaleId == saleId && x.StoreId == store.StoreId,
                            cancellationToken);

                    if (sale == null)
                    {
                        return (false, "NOT_FOUND", "Sale not found.", null);
                    }

                    if (sale.SaleStatus != "COMPLETED")
                    {
                        return (
                            false,
                            "CONFLICT",
                            $"Only COMPLETED sales can be voided. Current status: {sale.SaleStatus}.",
                            null);
                    }

                    decimal restockedTotal = 0m;

                    foreach (var item in sale.SaleItems.OrderBy(x => x.ProductId).ThenBy(x => x.SaleItemId))
                    {
                        var inventory = await _db.InventoryBalances
                            .SingleOrDefaultAsync(
                                x => x.StoreId == store.StoreId && x.ProductId == item.ProductId,
                                cancellationToken);

                        if (inventory == null)
                        {
                            return (
                                false,
                                "CONFLICT",
                                $"Inventory balance not found for product {item.ProductId}.",
                                null);
                        }

                        inventory.QuantityOnHand = checked(inventory.QuantityOnHand + item.Quantity);
                        inventory.UpdatedAt = now;
                        restockedTotal = checked(restockedTotal + item.Quantity);

                        string movementRequestId = $"VOID-{sale.SaleId}-{item.SaleItemId}";
                        bool movementExists = await _db.StockMovements
                            .AsNoTracking()
                            .AnyAsync(x => x.MovementRequestId == movementRequestId, cancellationToken);

                        if (!movementExists)
                        {
                            _db.StockMovements.Add(new StockMovement
                            {
                                MovementRequestId = movementRequestId,
                                InventoryBalanceId = inventory.InventoryBalanceId,
                                MovementType = "VOID",
                                QuantityChange = item.Quantity,
                                SourceType = "SALE_VOID",
                                SourceId = sale.SaleId.ToString(),
                                Reason = reason ?? $"Void sale {sale.SaleNumber}",
                                CreatedAt = now,
                                PerformedByUserId = performedByUserId
                            });
                        }
                    }

                    sale.SaleStatus = "VOIDED";
                    sale.VoidReason = reason;
                    sale.VoidedAt = now;
                    sale.VoidedByUserId = performedByUserId;

                    await _db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);

                    await _auditLogWriter.WriteAsync(
                        storeId: store.StoreId,
                        actorUserId: performedByUserId,
                        actionCode: "SALE_VOIDED",
                        entityType: "Sale",
                        entityId: sale.SaleId.ToString(),
                        outcome: "SUCCESS",
                        details: new
                        {
                            StoreCode = store.StoreCode,
                            SaleNumber = sale.SaleNumber,
                            VoidReason = reason,
                            RestockedTotalQuantity = restockedTotal
                        },
                        cancellationToken: cancellationToken);

                    return (
                        true,
                        "OK",
                        null,
                        new VoidSaleResponseDto
                        {
                            SaleId = sale.SaleId,
                            SaleNumber = sale.SaleNumber,
                            StoreCode = store.StoreCode,
                            SaleStatus = sale.SaleStatus,
                            VoidReason = sale.VoidReason,
                            VoidedAt = sale.VoidedAt,
                            VoidedByUserId = sale.VoidedByUserId,
                            RestockedTotalQuantity = restockedTotal
                        });
                }
                catch (DbUpdateException ex)
                    when (ex.InnerException is SqlException sql &&
                          (sql.Number == 2601 || sql.Number == 2627 || sql.Number == 1205))
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Concurrent update conflict while voiding sale.", null);
                }
                catch (SqlException ex) when (ex.Number == 1205)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Database concurrency conflict while voiding sale.", null);
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Concurrent update conflict while voiding sale.", null);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw;
                }
            });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, RefundSaleResponseDto? Data)> RefundSaleAsync(
        string storeCode,
        int saleId,
        int performedByUserId,
        RefundSaleRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) ||
            saleId <= 0 ||
            performedByUserId <= 0 ||
            request == null ||
            request.Items == null ||
            request.Items.Count == 0)
        {
            return (false, "BAD_REQUEST", "Invalid refund request.", null);
        }

        if (request.Items.Any(x => x.SaleItemId <= 0 || x.Quantity <= 0m || x.Quantity > 999999m))
        {
            return (false, "BAD_REQUEST", "Invalid sale item or refund quantity.", null);
        }

        if (request.RefundRequestId == Guid.Empty)
        {
            return (false, "BAD_REQUEST", "RefundRequestId cannot be empty.", null);
        }

        if (request.Items.GroupBy(x => x.SaleItemId).Any(g => g.Count() > 1))
        {
            return (false, "BAD_REQUEST", "Duplicate sale items in refund request.", null);
        }

        string? reason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        if (reason is { Length: > 500 })
        {
            return (false, "BAD_REQUEST", "Reason must be 500 characters or fewer.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.StoreCode == storeCode && x.IsActive, cancellationToken);

        if (store == null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool canRefund = await (
            from a in _db.UserStoreRoles.AsNoTracking()
            join u in _db.Users.AsNoTracking() on a.UserId equals u.UserId
            join r in _db.Roles.AsNoTracking() on a.RoleId equals r.RoleId
            where a.UserId == performedByUserId
                  && a.StoreId == store.StoreId
                  && u.IsActive
                  && r.IsActive
                  && (r.RoleCode == "ADMIN" || r.RoleCode == "MANAGER")
            select a.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!canRefund)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can refund a sale.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, RefundSaleResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();
                var now = DateTimeOffset.UtcNow;
                string refundBatchId = request.RefundRequestId.HasValue
                    ? request.RefundRequestId.Value.ToString("N")
                    : Guid.NewGuid().ToString("N")[..12];

                await using var transaction = await _db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);

                try
                {
                    var sale = await _db.Sales
                        .Include(x => x.SaleItems)
                        .SingleOrDefaultAsync(
                            x => x.SaleId == saleId && x.StoreId == store.StoreId,
                            cancellationToken);

                    if (sale == null)
                    {
                        return (false, "NOT_FOUND", "Sale not found.", null);
                    }

                    if (request.RefundRequestId.HasValue)
                    {
                        string batchPrefix = $"REFUND-{sale.SaleId}-{refundBatchId}-";
                        var existingBatchMovements = await _db.StockMovements
                            .AsNoTracking()
                            .Where(x =>
                                x.SourceType == "SALE_REFUND" &&
                                x.SourceId == sale.SaleId.ToString() &&
                                x.MovementRequestId.StartsWith(batchPrefix))
                            .ToListAsync(cancellationToken);

                        if (existingBatchMovements.Count > 0)
                        {
                            var itemMap = sale.SaleItems.ToDictionary(x => x.SaleItemId);
                            decimal existingRestocked = 0m;
                            decimal existingRefunded = 0m;

                            foreach (var mv in existingBatchMovements)
                            {
                                var parts = mv.MovementRequestId.Split('-');
                                if (parts.Length >= 4 &&
                                    int.TryParse(parts[^1], out int sItemId) &&
                                    itemMap.TryGetValue(sItemId, out var sItem))
                                {
                                    decimal unitEff = sItem.Quantity > 0m ? sItem.LineTotal / sItem.Quantity : sItem.UnitPrice;
                                    existingRestocked += mv.QuantityChange;
                                    existingRefunded += decimal.Round(unitEff * mv.QuantityChange, 2, MidpointRounding.AwayFromZero);
                                }
                            }

                            return (
                                true,
                                "OK",
                                null,
                                new RefundSaleResponseDto
                                {
                                    SaleId = sale.SaleId,
                                    SaleNumber = sale.SaleNumber,
                                    StoreCode = store.StoreCode,
                                    SaleStatus = sale.SaleStatus,
                                    RefundedAmount = existingRefunded,
                                    RestockedTotalQuantity = existingRestocked,
                                    RefundedAt = existingBatchMovements[0].CreatedAt,
                                    RefundedByUserId = existingBatchMovements[0].PerformedByUserId ?? performedByUserId
                                });
                        }
                    }

                    if (sale.SaleStatus == "VOIDED")
                    {
                        return (false, "CONFLICT", "Cannot refund a VOIDED sale.", null);
                    }

                    if (sale.SaleStatus != "COMPLETED" && sale.SaleStatus != "PARTIALLY_REFUNDED")
                    {
                        return (
                            false,
                            "CONFLICT",
                            $"Sale status {sale.SaleStatus} is not eligible for refund.",
                            null);
                    }

                    var saleItemMap = sale.SaleItems.ToDictionary(x => x.SaleItemId);

                    foreach (var reqItem in request.Items)
                    {
                        if (!saleItemMap.ContainsKey(reqItem.SaleItemId))
                        {
                            return (
                                false,
                                "BAD_REQUEST",
                                $"Sale item {reqItem.SaleItemId} does not belong to sale {sale.SaleId}.",
                                null);
                        }
                    }

                    string prefix = $"REFUND-{sale.SaleId}-";
                    var previousRefundMovements = await _db.StockMovements
                        .AsNoTracking()
                        .Where(x =>
                            x.SourceType == "SALE_REFUND" &&
                            x.SourceId == sale.SaleId.ToString() &&
                            x.MovementRequestId.StartsWith(prefix))
                        .Select(x => new { x.MovementRequestId, x.QuantityChange })
                        .ToListAsync(cancellationToken);

                    var refundedBySaleItemId = new Dictionary<int, decimal>();
                    foreach (var mv in previousRefundMovements)
                    {
                        var parts = mv.MovementRequestId.Split('-');
                        if (parts.Length >= 4 && int.TryParse(parts[^1], out int parsedSaleItemId))
                        {
                            refundedBySaleItemId[parsedSaleItemId] =
                                refundedBySaleItemId.GetValueOrDefault(parsedSaleItemId) + mv.QuantityChange;
                        }
                    }

                    var refundPlan = new List<(SaleItem SaleItem, decimal RefundQty, decimal LineRefundAmount)>();
                    decimal refundedAmount = 0m;
                    decimal restockedTotal = 0m;

                    foreach (var reqItem in request.Items)
                    {
                        var saleItem = saleItemMap[reqItem.SaleItemId];
                        decimal alreadyRefunded = refundedBySaleItemId.GetValueOrDefault(saleItem.SaleItemId);
                        decimal remainingRefundable = saleItem.Quantity - alreadyRefunded;

                        if (reqItem.Quantity <= 0m || reqItem.Quantity > remainingRefundable)
                        {
                            return (
                                false,
                                "BAD_REQUEST",
                                $"Refund quantity {reqItem.Quantity} exceeds refundable quantity {remainingRefundable} for item {saleItem.SaleItemId}.",
                                null);
                        }

                        decimal unitEffectivePrice = saleItem.Quantity > 0m
                            ? saleItem.LineTotal / saleItem.Quantity
                            : saleItem.UnitPrice;

                        decimal lineRefundAmount = decimal.Round(
                            checked(unitEffectivePrice * reqItem.Quantity),
                            2,
                            MidpointRounding.AwayFromZero);

                        refundedAmount = checked(refundedAmount + lineRefundAmount);
                        restockedTotal = checked(restockedTotal + reqItem.Quantity);
                        refundPlan.Add((saleItem, reqItem.Quantity, lineRefundAmount));
                    }

                    foreach (var entry in refundPlan
                        .OrderBy(x => x.SaleItem.ProductId)
                        .ThenBy(x => x.SaleItem.SaleItemId))
                    {
                        var inventory = await _db.InventoryBalances
                            .SingleOrDefaultAsync(
                                x => x.StoreId == store.StoreId && x.ProductId == entry.SaleItem.ProductId,
                                cancellationToken);

                        if (inventory == null)
                        {
                            return (
                                false,
                                "CONFLICT",
                                $"Inventory balance not found for product {entry.SaleItem.ProductId}.",
                                null);
                        }

                        inventory.QuantityOnHand = checked(inventory.QuantityOnHand + entry.RefundQty);
                        inventory.UpdatedAt = now;

                        string movementRequestId =
                            $"REFUND-{sale.SaleId}-{refundBatchId}-{entry.SaleItem.SaleItemId}";

                        _db.StockMovements.Add(new StockMovement
                        {
                            MovementRequestId = movementRequestId,
                            InventoryBalanceId = inventory.InventoryBalanceId,
                            MovementType = "RETURN",
                            QuantityChange = entry.RefundQty,
                            SourceType = "SALE_REFUND",
                            SourceId = sale.SaleId.ToString(),
                            Reason = reason ?? $"Refund sale {sale.SaleNumber}",
                            CreatedAt = now,
                            PerformedByUserId = performedByUserId
                        });
                    }

                    bool isFullyRefunded = sale.SaleItems.All(si =>
                    {
                        decimal prev = refundedBySaleItemId.GetValueOrDefault(si.SaleItemId);
                        decimal currentRefund = refundPlan
                            .Where(rp => rp.SaleItem.SaleItemId == si.SaleItemId)
                            .Sum(rp => rp.RefundQty);
                        return (prev + currentRefund) >= si.Quantity;
                    });

                    sale.SaleStatus = isFullyRefunded ? "REFUNDED" : "PARTIALLY_REFUNDED";

                    await _db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);

                    await _auditLogWriter.WriteAsync(
                        storeId: store.StoreId,
                        actorUserId: performedByUserId,
                        actionCode: "SALE_REFUNDED",
                        entityType: "Sale",
                        entityId: sale.SaleId.ToString(),
                        outcome: "SUCCESS",
                        details: new
                        {
                            StoreCode = store.StoreCode,
                            SaleNumber = sale.SaleNumber,
                            SaleStatus = sale.SaleStatus,
                            RefundedAmount = refundedAmount,
                            RestockedTotalQuantity = restockedTotal,
                            Reason = reason
                        },
                        cancellationToken: cancellationToken);

                    return (
                        true,
                        "OK",
                        null,
                        new RefundSaleResponseDto
                        {
                            SaleId = sale.SaleId,
                            SaleNumber = sale.SaleNumber,
                            StoreCode = store.StoreCode,
                            SaleStatus = sale.SaleStatus,
                            RefundedAmount = refundedAmount,
                            RestockedTotalQuantity = restockedTotal,
                            RefundedAt = now,
                            RefundedByUserId = performedByUserId
                        });
                }
                catch (DbUpdateException ex)
                    when (ex.InnerException is SqlException sql &&
                          (sql.Number == 2601 || sql.Number == 2627 || sql.Number == 1205))
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Concurrent update conflict while refunding sale.", null);
                }
                catch (SqlException ex) when (ex.Number == 1205)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Database concurrency conflict while refunding sale.", null);
                }
                catch (DbUpdateConcurrencyException)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    return (false, "CONFLICT", "Concurrent update conflict while refunding sale.", null);
                }
                catch
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    _db.ChangeTracker.Clear();
                    throw;
                }
            });
    }

    private async Task<CreateSaleResult?> FindExistingSaleAsync(
        string checkoutKey,
        int storeId,
        int registerId,
        long cashierShiftId,
        int userId,
        CreateSaleRequestDto request,
        string storeCode,
        string registerCode,
        CancellationToken ct)
    {
        var existing = await _db.Sales
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.CheckoutRequestId == checkoutKey,
                ct);

        if (existing == null)
        {
            return null;
        }

        var items = await _db.SaleItems
            .AsNoTracking()
            .Where(x => x.SaleId == existing.SaleId)
            .OrderBy(x => x.LineNumber)
            .Select(x => new CreateSaleItemResponseDto
            {
                ProductId = x.ProductId,
                SKU = x.SKUAtSale,
                ProductName = x.ProductNameAtSale,
                UnitName = x.UnitNameAtSale,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice,
                DiscountAmount = x.DiscountAmount,
                TaxAmount = x.TaxAmount,
                LineTotal = x.LineTotal
            })
            .ToListAsync(ct);

        var payment = await _db.Payments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.SaleId == existing.SaleId &&
                     x.PaymentRequestId == "CASH-" + checkoutKey,
                ct);

        bool sameRequest =
            existing.StoreId == storeId &&
            existing.RegisterId == registerId &&
            existing.CashierShiftId == cashierShiftId &&
            existing.CreatedByUserId == userId &&
            existing.SaleStatus == "COMPLETED" &&
            payment != null &&
            payment.PaymentMethod == "CASH" &&
            payment.PaymentStatus == "CONFIRMED" &&
            existing.DiscountTotal == decimal.Round(
                request.DiscountTotal,
                2,
                MidpointRounding.AwayFromZero) &&
            payment.Amount == existing.GrandTotal &&
            payment.CashTendered == request.CashTendered &&
            items.Count == request.Items.Count &&
            request.Items.All(requestItem =>
                items.Any(savedItem =>
                    savedItem.ProductId == requestItem.ProductId &&
                    savedItem.Quantity == requestItem.Quantity));

        if (!sameRequest || payment is null)
        {
            return new(
                CreateSaleStatus.Conflict,
                Message: "CheckoutRequestId was already used " +
                         "for a different transaction.");
        }

        var response = new CreateSaleResponseDto
        {
            SaleId = existing.SaleId,
            SaleNumber = existing.SaleNumber,
            CheckoutRequestId = request.CheckoutRequestId,
            StoreCode = storeCode,
            RegisterCode = registerCode,
            CashierShiftId = existing.CashierShiftId,
            CurrencyCode = existing.CurrencyCode,
            SoldAt = existing.SoldAt,
            Subtotal = existing.Subtotal,
            DiscountTotal = existing.DiscountTotal,
            TaxTotal = existing.TaxTotal,
            GrandTotal = existing.GrandTotal,
            SaleStatus = existing.SaleStatus,
            PaymentMethod = payment.PaymentMethod,
            PaymentStatus = payment.PaymentStatus,
            CashTendered = payment.CashTendered ?? 0m,
            ChangeGiven = payment.ChangeGiven ?? 0m,
            Items = items
        };

        return new(
            CreateSaleStatus.Success,
            Sale: response);
    }
}