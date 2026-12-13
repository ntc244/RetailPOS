
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Sales.DTOs;
using RetailPOS.Application.Sales.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class SaleQueryService : ISaleQueryService
{
    private readonly RetailPosDbContext _db;

    public SaleQueryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SaleSummaryDto>?>
        GetRecentSalesAsync(
            string storeCode,
            int take = 20,
            CancellationToken cancellationToken = default)
    {
        // 1. Giới hạn số lượng hóa đơn
        take = Math.Clamp(take, 1, 100);

        // 2. Kiểm tra cửa hàng
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreCode == storeCode &&
                     x.IsActive,
                cancellationToken);

        if (store == null)
        {
            return null;
        }

        // 3. Lấy danh sách hóa đơn
        var sales = await (
            from sale in _db.Sales.AsNoTracking()

            join register in _db.Registers.AsNoTracking()
                on new
                {
                    sale.StoreId,
                    sale.RegisterId
                }
                equals new
                {
                    register.StoreId,
                    register.RegisterId
                }

            where sale.StoreId == store.StoreId

            orderby sale.SoldAt descending,
                    sale.SaleId descending

            select new SaleSummaryDto
            {
                SaleId = sale.SaleId,
                SaleNumber = sale.SaleNumber,

                StoreCode = store.StoreCode,
                RegisterCode = register.RegisterCode,

                CashierShiftId = sale.CashierShiftId,

                SoldAt = sale.SoldAt,
                CurrencyCode = sale.CurrencyCode,

                GrandTotal = sale.GrandTotal,
                SaleStatus = sale.SaleStatus
            }
        )
        .Take(take)
        .ToListAsync(cancellationToken);

        // 4. Trả danh sách
        return sales;
    }

    public async Task<SaleHistoryPageDto?> SearchSalesAsync(
        string storeCode,
        SaleHistorySearchDto search,
        CancellationToken cancellationToken = default)
    {
        int page = Math.Max(1, search.Page);
        int pageSize = Math.Clamp(search.PageSize, 1, 100);

        // 1. Kiểm tra cửa hàng
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (store == null)
            return null;

        // 2. Chuẩn bị truy vấn
        var query =
            from sale in _db.Sales.AsNoTracking()

            join register in _db.Registers.AsNoTracking()
                on new
                {
                    sale.StoreId,
                    sale.RegisterId
                }
                equals new
                {
                    register.StoreId,
                    register.RegisterId
                }

            where sale.StoreId == store.StoreId

            select new
            {
                Sale = sale,
                register.RegisterCode
            };

        // 3. Tìm theo mã hóa đơn
        if (!string.IsNullOrWhiteSpace(search.SaleNumber))
        {
            string keyword = search.SaleNumber.Trim();

            query = query.Where(x =>
                x.Sale.SaleNumber.Contains(keyword));
        }

        // 4. Lọc theo quầy thu ngân
        if (!string.IsNullOrWhiteSpace(search.RegisterCode))
        {
            string code = search.RegisterCode.Trim();

            query = query.Where(x =>
                x.RegisterCode == code);
        }

        // 5. Lọc theo ca
        if (search.CashierShiftId.HasValue)
        {
            int shiftId = search.CashierShiftId.Value;

            query = query.Where(x =>
                x.Sale.CashierShiftId == shiftId);
        }

        // 6. Múi giờ địa phương của cửa hàng
        // Đài Loan UTC+8, Việt Nam UTC+7
        TimeSpan utcOffset =
            store.StoreCode.StartsWith(
                "VN-",
                StringComparison.OrdinalIgnoreCase)
            ? TimeSpan.FromHours(7)
            : TimeSpan.FromHours(8);

        // 7. Từ đầu ngày địa phương
        if (search.FromDate.HasValue)
        {
            DateTimeOffset startDate =
                new DateTimeOffset(
                    search.FromDate.Value.ToDateTime(
                        TimeOnly.MinValue),
                    utcOffset);

            query = query.Where(x =>
                x.Sale.SoldAt >= startDate);
        }

        // 8. Đến trước đầu ngày kế tiếp
        if (search.ToDate.HasValue)
        {
            DateTimeOffset endExclusive =
                new DateTimeOffset(
                    search.ToDate.Value.ToDateTime(
                        TimeOnly.MinValue),
                    utcOffset).AddDays(1);

            query = query.Where(x =>
                x.Sale.SoldAt < endExclusive);
        }

        // 9. Đếm toàn bộ kết quả phù hợp
        int totalCount = await query
            .CountAsync(cancellationToken);

        if (totalCount == 0)
        {
            return new SaleHistoryPageDto
            {
                Page = page,
                PageSize = pageSize,
                TotalCount = 0,
                Items = []
            };
        }

        // 10. Phân trang
        int skip = checked((page - 1) * pageSize);

        var items = await query
            .OrderByDescending(x => x.Sale.SoldAt)
            .ThenByDescending(x => x.Sale.SaleId)
            .Skip(skip)
            .Take(pageSize)
            .Select(x => new SaleSummaryDto
            {
                SaleId = x.Sale.SaleId,
                SaleNumber = x.Sale.SaleNumber,

                StoreCode = store.StoreCode,
                RegisterCode = x.RegisterCode,

                CashierShiftId = x.Sale.CashierShiftId,

                SoldAt = x.Sale.SoldAt,
                CurrencyCode = x.Sale.CurrencyCode,

                GrandTotal = x.Sale.GrandTotal,
                SaleStatus = x.Sale.SaleStatus
            })
            .ToListAsync(cancellationToken);

        // 11. Trả kết quả phân trang
        return new SaleHistoryPageDto
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            Items = items
        };
    }

    public async Task<SaleDetailDto?> GetSaleDetailAsync(
        string storeCode,
        int saleId,
        CancellationToken cancellationToken = default)
    {
        // 1. Tìm hóa đơn thuộc đúng cửa hàng
        var sale = await (
            from s in _db.Sales.AsNoTracking()

            join store in _db.Stores.AsNoTracking()
                on s.StoreId equals store.StoreId

            join register in _db.Registers.AsNoTracking()
                on new { s.StoreId, s.RegisterId }
                equals new
                {
                    register.StoreId,
                    register.RegisterId
                }

            where s.SaleId == saleId
                  && store.StoreCode == storeCode
                  && store.IsActive

            select new
            {
                s.SaleId,
                s.SaleNumber,
                store.StoreCode,
                register.RegisterCode,
                s.CashierShiftId,
                s.SoldAt,
                s.CurrencyCode,
                s.Subtotal,
                s.DiscountTotal,
                s.TaxTotal,
                s.GrandTotal,
                s.SaleStatus
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (sale == null)
        {
            return null;
        }

        // 2. Lấy chi tiết sản phẩm
        var items = await _db.SaleItems
            .AsNoTracking()
            .Where(x => x.SaleId == saleId)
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
            .ToListAsync(cancellationToken);

        // 3. Lấy các bản ghi thanh toán
        var payments = await _db.Payments
            .AsNoTracking()
            .Where(x => x.SaleId == saleId)
            .OrderBy(x => x.PaymentId)
            .Select(x => new SalePaymentDetailDto
            {
                PaymentId = x.PaymentId,
                PaymentMethod = x.PaymentMethod,
                Amount = x.Amount,
                PaymentStatus = x.PaymentStatus,
                CashTendered = x.CashTendered,
                ChangeGiven = x.ChangeGiven,
                ReferenceNumber = x.ReferenceNumber,
                ConfirmedAt = x.ConfirmedAt
            })
            .ToListAsync(cancellationToken);

        // 4. Tổng hợp dữ liệu trả về
        return new SaleDetailDto
        {
            SaleId = sale.SaleId,
            SaleNumber = sale.SaleNumber,
            StoreCode = sale.StoreCode,
            RegisterCode = sale.RegisterCode,
            CashierShiftId = sale.CashierShiftId,
            SoldAt = sale.SoldAt,
            CurrencyCode = sale.CurrencyCode,
            Subtotal = sale.Subtotal,
            DiscountTotal = sale.DiscountTotal,
            TaxTotal = sale.TaxTotal,
            GrandTotal = sale.GrandTotal,
            SaleStatus = sale.SaleStatus,
            Items = items,
            Payments = payments
        };
    }


}
