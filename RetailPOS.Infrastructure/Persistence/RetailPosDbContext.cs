using Microsoft.EntityFrameworkCore;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence
{
    public class RetailPosDbContext : DbContext
    {
        public RetailPosDbContext(
            DbContextOptions<RetailPosDbContext> options)
            : base(options)
        {
        }

        // 1. Cửa hàng và quầy thu ngân
        public DbSet<Store> Stores => Set<Store>();
        public DbSet<Register> Registers => Set<Register>();

        // 2. Sản phẩm và giá bán
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Product> Products => Set<Product>();
        public DbSet<ProductBarcode> ProductBarcodes
            => Set<ProductBarcode>();
        public DbSet<ProductPrice> ProductPrices
            => Set<ProductPrice>();

        // 3. Quản lý tồn kho
        public DbSet<InventoryBalance> InventoryBalances
            => Set<InventoryBalance>();
        public DbSet<StockMovement> StockMovements
                => Set<StockMovement>();

        public DbSet<Stocktake> Stocktakes
            => Set<Stocktake>();

        public DbSet<StocktakeItem> StocktakeItems
                => Set<StocktakeItem>();

        public DbSet<Supplier> Suppliers
            => Set<Supplier>();

        // 4. Bán hàng và thanh toán
        public DbSet<Sale> Sales => Set<Sale>();
        public DbSet<SaleItem> SaleItems => Set<SaleItem>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<CashierShift> CashierShifts
            => Set<CashierShift>();

        // 5. Nhân viên và phân quyền
        public DbSet<User> Users => Set<User>();
        public DbSet<Role> Roles => Set<Role>();
        public DbSet<UserStoreRole> UserStoreRoles
            => Set<UserStoreRole>();

        // 6. Nhật ký hệ thống
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.ApplyConfigurationsFromAssembly(
                typeof(RetailPosDbContext).Assembly);

            // Tối ưu truy vấn báo cáo doanh thu và tìm kiếm hóa đơn theo thời gian
            modelBuilder.Entity<Sale>()
                .HasIndex(x => new { x.StoreId, x.SoldAt })
                .HasDatabaseName("IX_Sales_StoreId_SoldAt");

            modelBuilder.Entity<Sale>()
                .HasIndex(x => new { x.StoreId, x.SaleStatus, x.SoldAt })
                .HasDatabaseName("IX_Sales_StoreId_SaleStatus_SoldAt");

            // Tối ưu tra cứu biến động kho theo chứng từ gốc (SALE, SALE_VOID, SALE_REFUND)
            modelBuilder.Entity<StockMovement>()
                .HasIndex(x => new { x.SourceType, x.SourceId })
                .HasDatabaseName("IX_StockMovements_SourceType_SourceId");

            // Tối ưu cảnh báo hàng sắp hết tồn kho
            modelBuilder.Entity<InventoryBalance>()
                .HasIndex(x => new { x.StoreId, x.QuantityOnHand })
                .HasDatabaseName("IX_InventoryBalances_StoreId_QuantityOnHand");

            // Tối ưu lọc nhật ký kiểm toán theo mã hành động
            modelBuilder.Entity<AuditLog>()
                .HasIndex(x => new { x.StoreId, x.ActionCode, x.OccurredAt })
                .HasDatabaseName("IX_AuditLogs_StoreId_ActionCode_OccurredAt");

            // Tối ưu truy vấn danh sách ca làm việc theo cửa hàng và thời gian mở ca
            modelBuilder.Entity<CashierShift>()
                .HasIndex(x => new { x.StoreId, x.OpenedAt })
                .HasDatabaseName("IX_CashierShifts_StoreId_OpenedAt");
        }

    }
}
