using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Sales.DTOs;
using RetailPOS.Application.Sales.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;
using RetailPOS.Infrastructure.Services;

namespace RetailPOS.Tests;

public sealed class SaleServiceTests
{
    private sealed class FakeAuditLogWriter : IAuditLogWriter
    {
        public List<(int? StoreId, int? ActorUserId, string ActionCode, string EntityType, string EntityId, string Outcome)> Entries { get; } = [];

        public Task WriteAsync(
            int? storeId,
            int? actorUserId,
            string actionCode,
            string entityType,
            string entityId,
            string outcome,
            object? details = null,
            CancellationToken cancellationToken = default)
        {
            Entries.Add((storeId, actorUserId, actionCode, entityType, entityId, outcome));
            return Task.CompletedTask;
        }
    }

    private static async Task<(int CashierUserId, int ManagerUserId, long ShiftId, int ProductId)> SeedStoreScenarioAsync(
        RetailPosDbContext db,
        decimal initialStock = 10m,
        decimal sellingPrice = 50m)
    {
        var now = DateTimeOffset.UtcNow;

        var store = new Store
        {
            StoreCode = "VN-HCM-01",
            StoreName = "Cửa hàng Quận 1",
            CountryCode = "VN",
            CurrencyCode = "VND",
            TimeZoneId = "Asia/Ho_Chi_Minh",
            IsActive = true
        };
        db.Stores.Add(store);
        await db.SaveChangesAsync();

        var register = new Register
        {
            StoreId = store.StoreId,
            RegisterCode = "POS-01",
            RegisterName = "Quầy 01",
            IsActive = true
        };
        db.Registers.Add(register);

        var cashier = new User
        {
            UserName = "cashier01",
            DisplayName = "Thu ngân 01",
            Email = "cashier01@retailpos.local",
            PasswordHash = "HASH",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var manager = new User
        {
            UserName = "manager01",
            DisplayName = "Quản lý 01",
            Email = "manager01@retailpos.local",
            PasswordHash = "HASH",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Users.AddRange(cashier, manager);
        await db.SaveChangesAsync();

        // RoleId 2 = MANAGER, RoleId 3 = CASHIER (đã seed sẵn qua HasData)
        db.UserStoreRoles.AddRange(
            new UserStoreRole
            {
                UserId = cashier.UserId,
                StoreId = store.StoreId,
                RoleId = 3,
                AssignedAt = now
            },
            new UserStoreRole
            {
                UserId = manager.UserId,
                StoreId = store.StoreId,
                RoleId = 2,
                AssignedAt = now
            });

        var shift = new CashierShift
        {
            StoreId = store.StoreId,
            RegisterId = register.RegisterId,
            ShiftNumber = "SHIFT-001",
            ShiftStatus = "OPEN",
            OpeningCashAmount = 1000m,
            OpenedAt = now,
            OpenedByUserId = cashier.UserId
        };
        db.CashierShifts.Add(shift);

        var product = new Product
        {
            SKU = "SKU-WATER-500",
            ProductName = "Nước suối 500ml",
            UnitName = "Chai",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Products.Add(product);
        await db.SaveChangesAsync();

        db.ProductPrices.Add(new ProductPrice
        {
            StoreId = store.StoreId,
            ProductId = product.ProductId,
            SellingPrice = sellingPrice,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        });

        db.InventoryBalances.Add(new InventoryBalance
        {
            StoreId = store.StoreId,
            ProductId = product.ProductId,
            QuantityOnHand = initialStock,
            UpdatedAt = now
        });

        await db.SaveChangesAsync();
        return (cashier.UserId, manager.UserId, shift.CashierShiftId, product.ProductId);
    }

    [Fact]
    public async Task CreateAsync_ValidCheckout_CalculatesTotalsAndDeductsInventory()
    {
        await using var scope = await TestDbContextFactory.CreateAsync();
        var (cashierId, _, shiftId, productId) = await SeedStoreScenarioAsync(scope.Db, initialStock: 10m, sellingPrice: 50m);

        var audit = new FakeAuditLogWriter();
        var service = new SaleService(scope.Db, audit);

        var request = new CreateSaleRequestDto
        {
            CheckoutRequestId = Guid.NewGuid(),
            DiscountTotal = 10m,
            CashTendered = 200m,
            Items =
            [
                new CreateSaleItemRequestDto { ProductId = productId, Quantity = 3m }
            ]
        };

        var result = await service.CreateAsync("VN-HCM-01", "POS-01", shiftId, cashierId, request);

        Assert.Equal(CreateSaleStatus.Success, result.Status);
        Assert.NotNull(result.Sale);
        Assert.Equal(150m, result.Sale!.Subtotal);
        Assert.Equal(10m, result.Sale.DiscountTotal);
        Assert.Equal(140m, result.Sale.GrandTotal);
        Assert.Equal(60m, result.Sale.ChangeGiven);

        var balance = await scope.Db.InventoryBalances.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        Assert.Equal(7m, balance.QuantityOnHand);
    }

    [Fact]
    public async Task CreateAsync_InsufficientStock_RejectsAndPreservesInventory()
    {
        await using var scope = await TestDbContextFactory.CreateAsync();
        var (cashierId, _, shiftId, productId) = await SeedStoreScenarioAsync(scope.Db, initialStock: 2m, sellingPrice: 50m);

        var service = new SaleService(scope.Db, new FakeAuditLogWriter());
        var request = new CreateSaleRequestDto
        {
            CheckoutRequestId = Guid.NewGuid(),
            DiscountTotal = 0m,
            CashTendered = 500m,
            Items =
            [
                new CreateSaleItemRequestDto { ProductId = productId, Quantity = 5m }
            ]
        };

        var result = await service.CreateAsync("VN-HCM-01", "POS-01", shiftId, cashierId, request);

        Assert.Equal(CreateSaleStatus.InsufficientStock, result.Status);

        var balance = await scope.Db.InventoryBalances.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        Assert.Equal(2m, balance.QuantityOnHand);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCheckoutRequestId_IsIdempotentAndDoesNotDoubleDeduct()
    {
        await using var scope = await TestDbContextFactory.CreateAsync();
        var (cashierId, _, shiftId, productId) = await SeedStoreScenarioAsync(scope.Db, initialStock: 10m, sellingPrice: 50m);

        var service = new SaleService(scope.Db, new FakeAuditLogWriter());
        var checkoutId = Guid.NewGuid();
        var request = new CreateSaleRequestDto
        {
            CheckoutRequestId = checkoutId,
            DiscountTotal = 0m,
            CashTendered = 100m,
            Items =
            [
                new CreateSaleItemRequestDto { ProductId = productId, Quantity = 2m }
            ]
        };

        var first = await service.CreateAsync("VN-HCM-01", "POS-01", shiftId, cashierId, request);
        var second = await service.CreateAsync("VN-HCM-01", "POS-01", shiftId, cashierId, request);

        Assert.Equal(CreateSaleStatus.Success, first.Status);
        Assert.Equal(CreateSaleStatus.Success, second.Status);
        Assert.Equal(first.Sale!.SaleId, second.Sale!.SaleId);
        Assert.Equal(first.Sale.SaleNumber, second.Sale.SaleNumber);

        var balance = await scope.Db.InventoryBalances.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        Assert.Equal(8m, balance.QuantityOnHand);
        Assert.Equal(1, await scope.Db.Sales.CountAsync());
    }

    [Fact]
    public async Task VoidAndRefund_EnforcesManagerRole_RestocksInventory_AndWritesAuditLog()
    {
        await using var scope = await TestDbContextFactory.CreateAsync();
        var (cashierId, managerId, shiftId, productId) = await SeedStoreScenarioAsync(scope.Db, initialStock: 10m, sellingPrice: 50m);

        var audit = new FakeAuditLogWriter();
        var service = new SaleService(scope.Db, audit);

        var createResult = await service.CreateAsync(
            "VN-HCM-01",
            "POS-01",
            shiftId,
            cashierId,
            new CreateSaleRequestDto
            {
                CheckoutRequestId = Guid.NewGuid(),
                DiscountTotal = 0m,
                CashTendered = 200m,
                Items = [new CreateSaleItemRequestDto { ProductId = productId, Quantity = 4m }]
            });

        int saleId = checked((int)createResult.Sale!.SaleId);
        int saleItemId = await scope.Db.SaleItems.Where(x => x.SaleId == saleId).Select(x => x.SaleItemId).SingleAsync();

        // Thu ngân thường không được hoàn tiền
        var cashierRefund = await service.RefundSaleAsync(
            "VN-HCM-01",
            saleId,
            cashierId,
            new RefundSaleRequestDto
            {
                RefundRequestId = Guid.NewGuid(),
                Reason = "Khách đổi ý",
                Items = [new RefundSaleItemRequestDto { SaleItemId = saleItemId, Quantity = 1m }]
            });

        Assert.False(cashierRefund.Ok);
        Assert.Equal("FORBIDDEN", cashierRefund.ErrorCode);

        // Quản lý hoàn trả 1 sản phẩm (gửi 2 lần cùng RefundRequestId để kiểm tra chống trùng)
        var refundId = Guid.NewGuid();
        var refundReq = new RefundSaleRequestDto
        {
            RefundRequestId = refundId,
            Reason = "Khách trả lại 1 chai",
            Items = [new RefundSaleItemRequestDto { SaleItemId = saleItemId, Quantity = 1m }]
        };

        var refund1 = await service.RefundSaleAsync("VN-HCM-01", saleId, managerId, refundReq);
        var refund2 = await service.RefundSaleAsync("VN-HCM-01", saleId, managerId, refundReq);

        Assert.True(refund1.Ok);
        Assert.True(refund2.Ok);
        Assert.Equal("PARTIALLY_REFUNDED", refund1.Data!.SaleStatus);
        Assert.Equal(50m, refund1.Data.RefundedAmount);
        Assert.Equal(1m, refund2.Data!.RestockedTotalQuantity);

        // Tồn kho ban đầu 10 - bán 4 + hoàn 1 = 7
        var balance = await scope.Db.InventoryBalances.AsNoTracking().SingleAsync(x => x.ProductId == productId);
        Assert.Equal(7m, balance.QuantityOnHand);
        Assert.Contains(audit.Entries, e => e.ActionCode == "SALE_REFUNDED" && e.EntityId == saleId.ToString());
    }
}