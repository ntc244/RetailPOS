
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Reports.DTOs;
using RetailPOS.Application.Reports.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class RevenueReportService : IRevenueReportService
{
    private readonly RetailPosDbContext _db;

    public RevenueReportService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<RevenueReportDto?> GetRevenueReportAsync(
        string storeCode,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra khoảng ngày
        int dayCount = toDate.DayNumber - fromDate.DayNumber + 1;

        if (dayCount < 1 ||
            dayCount > 31 ||
            toDate == DateOnly.MaxValue)
        {
            throw new ArgumentException(
                "Report period must be between 1 and 31 days.");
        }

        // 2. Tìm cửa hàng
        var store = await _db.Stores
            .AsNoTracking()
            .Where(x => x.StoreCode == storeCode && x.IsActive)
            .Select(x => new
            {
                x.StoreId,
                x.StoreCode,
                x.CurrencyCode
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (store == null)
        {
            return null;
        }

        // 3. Chọn múi giờ theo cửa hàng
        string timeZoneId;
        string sqlTimeZoneId;

        if (store.StoreCode.StartsWith(
            "TW-", StringComparison.OrdinalIgnoreCase))
        {
            timeZoneId = "Asia/Taipei";
            sqlTimeZoneId = "Taipei Standard Time";
        }
        else if (store.StoreCode.StartsWith(
            "VN-", StringComparison.OrdinalIgnoreCase))
        {
            timeZoneId = "Asia/Ho_Chi_Minh";
            sqlTimeZoneId = "SE Asia Standard Time";
        }
        else
        {
            throw new NotSupportedException(
                "Store time zone is not configured.");
        }

        // 4. Tìm TimeZoneInfo
        TimeZoneInfo timeZone;

        try
        {
            timeZone =
                TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone =
                TimeZoneInfo.FindSystemTimeZoneById(
                    sqlTimeZoneId);
        }

        // 5. Chuyển giới hạn ngày địa phương sang UTC
        DateTime localFrom =
            fromDate.ToDateTime(TimeOnly.MinValue);

        DateTime localToExclusive =
            toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        DateTime utcFrom = TimeZoneInfo.ConvertTimeToUtc(
            localFrom, timeZone);

        DateTime utcToExclusive =
            TimeZoneInfo.ConvertTimeToUtc(
                localToExclusive, timeZone);

        var fromUtc = new DateTimeOffset(
            utcFrom, TimeSpan.Zero);

        var toUtc = new DateTimeOffset(
            utcToExclusive, TimeSpan.Zero);

        // 6. Nhóm hóa đơn theo ngày địa phương
        // SQL Server thực hiện GROUP BY, COUNT và SUM.
        var grouped = await _db.Sales
            .AsNoTracking()
            .Where(s =>
                s.StoreId == store.StoreId &&
                s.SaleStatus == "COMPLETED" &&
                s.SoldAt >= fromUtc &&
                s.SoldAt < toUtc)
            .GroupBy(s => new
            {
                Year = EF.Functions.AtTimeZone(
                    s.SoldAt, sqlTimeZoneId).Year,

                Month = EF.Functions.AtTimeZone(
                    s.SoldAt, sqlTimeZoneId).Month,

                Day = EF.Functions.AtTimeZone(
                    s.SoldAt, sqlTimeZoneId).Day
            })
            .Select(g => new
            {
                g.Key.Year,
                g.Key.Month,
                g.Key.Day,
                SaleCount = g.Count(),
                Revenue = g.Sum(s => s.GrandTotal)
            })
            .ToListAsync(cancellationToken);

        // 7. Chuyển kết quả thành Dictionary
        var dailyData = grouped.ToDictionary(
            x => new DateOnly(x.Year, x.Month, x.Day),
            x => x);

        // 8. Tạo đủ từng ngày, kể cả ngày không bán
        var dailyRevenues = new List<DailyRevenueDto>();

        for (int i = 0; i < dayCount; i++)
        {
            DateOnly date = fromDate.AddDays(i);

            if (dailyData.TryGetValue(date, out var data))
            {
                dailyRevenues.Add(new DailyRevenueDto
                {
                    Date = date,
                    CompletedSaleCount = data.SaleCount,
                    Revenue = data.Revenue
                });
            }
            else
            {
                dailyRevenues.Add(new DailyRevenueDto
                {
                    Date = date,
                    CompletedSaleCount = 0,
                    Revenue = 0m
                });
            }
        }

        // 9. Tính tổng doanh thu
        int completedSaleCount = dailyRevenues.Sum(
            x => x.CompletedSaleCount);

        decimal totalRevenue = dailyRevenues.Sum(
            x => x.Revenue);

        decimal averageSaleValue = completedSaleCount > 0
            ? Math.Round(
                totalRevenue / completedSaleCount,
                2,
                MidpointRounding.AwayFromZero)
            : 0m;

        // 10. Trả báo cáo hoàn chỉnh
        return new RevenueReportDto
        {
            StoreCode = store.StoreCode,
            CurrencyCode = store.CurrencyCode,
            TimeZoneId = timeZoneId,
            FromDate = fromDate,
            ToDate = toDate,
            CompletedSaleCount = completedSaleCount,
            TotalRevenue = totalRevenue,
            AverageSaleValue = averageSaleValue,
            DailyRevenues = dailyRevenues
        };
    }


    public async Task<RevenueBreakdownReportDto?>
        GetRevenueBreakdownAsync(
            string storeCode,
            DateOnly fromDate,
            DateOnly toDate,
            CancellationToken cancellationToken = default)
    {
        // 1. Tái sử dụng báo cáo tổng doanh thu
        var summary = await GetRevenueReportAsync(
            storeCode,
            fromDate,
            toDate,
            cancellationToken);

        if (summary == null)
            return null;

        // 2. Lấy StoreId
        int storeId = await _db.Stores
            .AsNoTracking()
            .Where(x =>
                x.StoreCode == storeCode && x.IsActive)
            .Select(x => x.StoreId)
            .SingleAsync(cancellationToken);

        // 3. Xác định múi giờ
        TimeZoneInfo timeZone;

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                summary.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            string windowsTimeZoneId =
                summary.TimeZoneId == "Asia/Taipei"
                    ? "Taipei Standard Time"
                    : "SE Asia Standard Time";

            timeZone = TimeZoneInfo.FindSystemTimeZoneById(
                windowsTimeZoneId);
        }

        // 4. Chuyển ngày địa phương thành UTC
        DateTime localFrom =
            fromDate.ToDateTime(TimeOnly.MinValue);

        DateTime localToExclusive =
            toDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var fromUtc = new DateTimeOffset(
            TimeZoneInfo.ConvertTimeToUtc(localFrom, timeZone),
            TimeSpan.Zero);

        var toUtc = new DateTimeOffset(
            TimeZoneInfo.ConvertTimeToUtc(
                localToExclusive, timeZone),
            TimeSpan.Zero);

        // 5. Tính doanh thu theo ca thu ngân
        var shiftRevenues = await (
            from sale in _db.Sales.AsNoTracking()

            join shift in _db.CashierShifts.AsNoTracking()
                on sale.CashierShiftId
                equals shift.CashierShiftId

            join register in _db.Registers.AsNoTracking()
                on new { sale.StoreId, sale.RegisterId }
                equals new
                {
                    register.StoreId,
                    register.RegisterId
                }

            where sale.StoreId == storeId
                  && sale.SaleStatus == "COMPLETED"
                  && sale.SoldAt >= fromUtc
                  && sale.SoldAt < toUtc

            group sale by new
            {
                shift.CashierShiftId,
                shift.ShiftNumber,
                shift.ShiftStatus,
                register.RegisterCode
            }
            into g

            select new ShiftRevenueDto
            {
                CashierShiftId = g.Key.CashierShiftId,
                ShiftNumber = g.Key.ShiftNumber,
                ShiftStatus = g.Key.ShiftStatus,
                RegisterCode = g.Key.RegisterCode,
                CompletedSaleCount = g.Count(),
                TotalRevenue = g.Sum(x => x.GrandTotal)
            }
        )
        .OrderByDescending(x => x.TotalRevenue)
        .ToListAsync(cancellationToken);

        // 6. Tổng tiền theo phương thức thanh toán
        var paymentMethods = await (
            from payment in _db.Payments.AsNoTracking()

            join sale in _db.Sales.AsNoTracking()
                on payment.SaleId equals sale.SaleId

            where sale.StoreId == storeId
                  && sale.SaleStatus == "COMPLETED"
                  && sale.SoldAt >= fromUtc
                  && sale.SoldAt < toUtc
                  && payment.PaymentStatus == "CONFIRMED"

            group payment by payment.PaymentMethod
            into g

            select new PaymentMethodRevenueDto
            {
                PaymentMethod = g.Key,
                ConfirmedPaymentCount = g.Count(),
                ConfirmedAmount = g.Sum(x => x.Amount)
            }
        )
        .OrderByDescending(x => x.ConfirmedAmount)
        .ToListAsync(cancellationToken);

        // 7. Tổng số tiền thanh toán
        decimal confirmedPaymentAmount =
            paymentMethods.Sum(x => x.ConfirmedAmount);

        // 8. Trả báo cáo tổng hợp
        return new RevenueBreakdownReportDto
        {
            StoreCode = summary.StoreCode,
            CurrencyCode = summary.CurrencyCode,
            TimeZoneId = summary.TimeZoneId,

            FromDate = summary.FromDate,
            ToDate = summary.ToDate,

            CompletedSaleCount = summary.CompletedSaleCount,
            TotalRevenue = summary.TotalRevenue,

            ConfirmedPaymentAmount = confirmedPaymentAmount,
            ShiftRevenues = shiftRevenues,
            PaymentMethods = paymentMethods
        };
    }

}
