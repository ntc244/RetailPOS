using Microsoft.EntityFrameworkCore;
using RetailPOS.Api.Services;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Services;

namespace RetailPOS.Tests;

public sealed class SecurityAndInventoryTests
{
    private sealed class NoOpAuditLogWriter : IAuditLogWriter
    {
        public Task WriteAsync(
            int? storeId,
            int? actorUserId,
            string actionCode,
            string entityType,
            string entityId,
            string outcome,
            object? details = null,
            CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    [Fact]
    public void TokenRevocationService_RevokesActiveJti_AndIgnoresExpiredJti()
    {
        var service = new InMemoryTokenRevocationService();
        string activeJti = Guid.NewGuid().ToString("N");
        string expiredJti = Guid.NewGuid().ToString("N");

        service.Revoke(activeJti, DateTimeOffset.UtcNow.AddMinutes(30));
        service.Revoke(expiredJti, DateTimeOffset.UtcNow.AddSeconds(-5));

        Assert.True(service.IsRevoked(activeJti));
        Assert.False(service.IsRevoked(expiredJti));
        Assert.False(service.IsRevoked("unknown-jti"));
    }

    [Fact]
    public async Task InventoryAdjustmentService_EnforcesRoleAndPreventsNegativeBalance()
    {
        await using var scope = await TestDbContextFactory.CreateAsync();
        var now = DateTimeOffset.UtcNow;

        var store = new Store
        {
            StoreCode = "VN-HN-01",
            StoreName = "Cửa hàng Hà Nội",
            CountryCode = "VN",
            CurrencyCode = "VND",
            TimeZoneId = "Asia/Ho_Chi_Minh",
            IsActive = true
        };
        scope.Db.Stores.Add(store);

        var cashier = new User
        {
            UserName = "cashier_hn",
            DisplayName = "Thu ngân HN",
            Email = "cashier_hn@retailpos.local",
            PasswordHash = "HASH",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        var manager = new User
        {
            UserName = "manager_hn",
            DisplayName = "Quản lý HN",
            Email = "manager_hn@retailpos.local",
            PasswordHash = "HASH",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        scope.Db.Users.AddRange(cashier, manager);

        var product = new Product
        {
            SKU = "SKU-SNACK-01",
            ProductName = "Bánh quy bơ",
            UnitName = "Hộp",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        scope.Db.Products.Add(product);
        await scope.Db.SaveChangesAsync();

        scope.Db.UserStoreRoles.AddRange(
            new UserStoreRole { UserId = cashier.UserId, StoreId = store.StoreId, RoleId = 3, AssignedAt = now },
            new UserStoreRole { UserId = manager.UserId, StoreId = store.StoreId, RoleId = 2, AssignedAt = now });

        scope.Db.InventoryBalances.Add(new InventoryBalance
        {
            StoreId = store.StoreId,
            ProductId = product.ProductId,
            QuantityOnHand = 5m,
            UpdatedAt = now
        });
        await scope.Db.SaveChangesAsync();

        var service = new InventoryAdjustmentService(scope.Db, new NoOpAuditLogWriter());

        // 1. Thu ngân không có quyền điều chỉnh kho
        var forbidden = await service.AdjustAsync(
            "VN-HN-01",
            cashier.UserId,
            new AdjustInventoryRequestDto
            {
                ProductId = product.ProductId,
                AdjustmentType = "DAMAGED",
                QuantityChange = -1m,
                Reason = "Hư hỏng bao bì",
                AdjustmentRequestId = Guid.NewGuid().ToString("N")
            });
        Assert.Equal(InventoryAdjustmentStatus.Forbidden, forbidden.Status);

        // 2. Quản lý điều chỉnh âm vượt quá tồn kho (5 - 8 = -3) phải bị chặn
        var insufficient = await service.AdjustAsync(
            "VN-HN-01",
            manager.UserId,
            new AdjustInventoryRequestDto
            {
                ProductId = product.ProductId,
                AdjustmentType = "LOST",
                QuantityChange = -8m,
                Reason = "Kiểm kê thiếu",
                AdjustmentRequestId = Guid.NewGuid().ToString("N")
            });
        Assert.Equal(InventoryAdjustmentStatus.InsufficientStock, insufficient.Status);

        // 3. Quản lý điều chỉnh hợp lệ (-2) thành công
        var created = await service.AdjustAsync(
            "VN-HN-01",
            manager.UserId,
            new AdjustInventoryRequestDto
            {
                ProductId = product.ProductId,
                AdjustmentType = "DAMAGED",
                QuantityChange = -2m,
                Reason = "Vỡ khi trưng bày",
                AdjustmentRequestId = Guid.NewGuid().ToString("N")
            });
        Assert.Equal(InventoryAdjustmentStatus.Created, created.Status);

        var balance = await scope.Db.InventoryBalances.AsNoTracking().SingleAsync(x => x.ProductId == product.ProductId);
        Assert.Equal(3m, balance.QuantityOnHand);
    }
}