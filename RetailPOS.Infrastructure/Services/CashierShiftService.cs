
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.CashierShifts.DTOs;
using RetailPOS.Application.CashierShifts.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;
using System.Data;


namespace RetailPOS.Infrastructure.Services;

public sealed class CashierShiftService : ICashierShiftService
{
    private readonly RetailPosDbContext _db;

    public CashierShiftService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<OpenCashierShiftResult> OpenAsync(
        string storeCode,
        string registerCode,
        int openedByUserId,
        decimal openingCashAmount,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra số tiền đầu ca
        if (openingCashAmount < 0m ||
            openingCashAmount > 99999999999999m)
        {
            return new(OpenCashierShiftStatus.InvalidAmount);
        }

        // 2. Tìm cửa hàng đang hoạt động
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                s => s.StoreCode == storeCode && s.IsActive,
                cancellationToken);

        if (store == null)
        {
            return new(OpenCashierShiftStatus.StoreNotFound);
        }

        // 3. Kiểm tra quyền hiện tại của nhân viên
        var hasPermission = await (
            from assignment in _db.UserStoreRoles.AsNoTracking()

            join user in _db.Users.AsNoTracking()
                on assignment.UserId equals user.UserId

            join role in _db.Roles.AsNoTracking()
                on assignment.RoleId equals role.RoleId

            where assignment.UserId == openedByUserId
                && assignment.StoreId == store.StoreId
                && user.IsActive
                && role.IsActive
                && (
                    role.RoleCode == "ADMIN" ||
                    role.RoleCode == "MANAGER" ||
                    role.RoleCode == "CASHIER"
                )

            select assignment.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!hasPermission)
        {
            return new(OpenCashierShiftStatus.Forbidden);
        }

        // 4. Tìm quầy thu ngân
        var register = await _db.Registers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                r => r.StoreId == store.StoreId
                  && r.RegisterCode == registerCode
                  && r.IsActive,
                cancellationToken);

        if (register == null)
        {
            return new(OpenCashierShiftStatus.RegisterNotFound);
        }

        // 5. Kiểm tra quầy đã có ca OPEN chưa
        bool alreadyOpen = await _db.CashierShifts
            .AsNoTracking()
            .AnyAsync(
                s => s.RegisterId == register.RegisterId
                  && s.ShiftStatus == "OPEN",
                cancellationToken);

        if (alreadyOpen)
        {
            return new(OpenCashierShiftStatus.AlreadyOpen);
        }

        // 6. Tạo số ca duy nhất
        var now = DateTimeOffset.UtcNow;

        var shiftNumber =
            $"SH-{now:yyyyMMddHHmmss}-{Guid.NewGuid():N}";

        // 7. Tạo ca thu ngân mới
        var shift = new CashierShift
        {
            StoreId = store.StoreId,
            RegisterId = register.RegisterId,

            ShiftNumber = shiftNumber,

            OpenedByUserId = openedByUserId,
            OpenedAt = now,

            OpeningCashAmount = openingCashAmount,
            ShiftStatus = "OPEN"
        };

        _db.CashierShifts.Add(shift);

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sql &&
                  (sql.Number == 2601 || sql.Number == 2627))
        {
            // Không giữ Entity chèn thất bại trong DbContext
            _db.Entry(shift).State = EntityState.Detached;

            // Kiểm tra có request khác vừa mở ca hay không
            bool openShiftExists = await _db.CashierShifts
                .AsNoTracking()
                .AnyAsync(
                    s => s.RegisterId == register.RegisterId
                      && s.ShiftStatus == "OPEN",
                    cancellationToken);

            if (openShiftExists)
            {
                return new(OpenCashierShiftStatus.AlreadyOpen);
            }

            // Không phải xung đột ca OPEN thì báo lỗi thực tế
            throw;
        }

        // 8. Trả kết quả thành công
        var response = new OpenCashierShiftResponseDto
        {
            CashierShiftId = shift.CashierShiftId,
            StoreCode = store.StoreCode,
            RegisterCode = register.RegisterCode,
            OpenedByUserId = openedByUserId,
            OpeningCashAmount = shift.OpeningCashAmount,
            CurrencyCode = store.CurrencyCode,
            OpenedAt = shift.OpenedAt,
            ShiftStatus = shift.ShiftStatus
        };

        return new(
            OpenCashierShiftStatus.Success,
            response);
    }


    public async Task<CloseCashierShiftResult> CloseAsync(
        string storeCode,
        string registerCode,
        long cashierShiftId,
        int closedByUserId,
        decimal countedCashAmount,
        CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra tiền kiểm đếm
        if (countedCashAmount < 0m ||
            countedCashAmount > 99999999999999m)
        {
            return new(CloseCashierShiftStatus.InvalidAmount);
        }

        // 2. Kiểm tra cửa hàng
        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (store == null)
            return new(CloseCashierShiftStatus.StoreNotFound);

        // 3. Kiểm tra quầy thu ngân
        var register = await _db.Registers
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.StoreId == store.StoreId &&
                     x.RegisterCode == registerCode,
                cancellationToken);

        if (register == null)
            return new(CloseCashierShiftStatus.RegisterNotFound);

        // 4. Kiểm tra quyền nhân viên
        var hasPermission = await (
            from a in _db.UserStoreRoles.AsNoTracking()
            join u in _db.Users.AsNoTracking()
                on a.UserId equals u.UserId
            join r in _db.Roles.AsNoTracking()
                on a.RoleId equals r.RoleId
            where a.UserId == closedByUserId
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
            return new(CloseCashierShiftStatus.Forbidden);

        // 5. Bắt đầu transaction
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // 6. Đồng bộ với giao dịch bán hàng.
            // SaleService cũng UPDATE cùng bản ghi ca
            // trước khi lưu hóa đơn.
            int affectedRows = await _db.CashierShifts
                .Where(x =>
                    x.CashierShiftId == cashierShiftId &&
                    x.StoreId == store.StoreId &&
                    x.RegisterId == register.RegisterId &&
                    x.ShiftStatus == "OPEN")
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(
                        x => x.ShiftStatus,
                        x => x.ShiftStatus),
                    cancellationToken);

            if (affectedRows != 1)
            {
                bool exists = await _db.CashierShifts
                    .AsNoTracking()
                    .AnyAsync(
                        x => x.CashierShiftId == cashierShiftId &&
                             x.StoreId == store.StoreId &&
                             x.RegisterId == register.RegisterId,
                        cancellationToken);

                return new(exists
                    ? CloseCashierShiftStatus.ShiftNotOpen
                    : CloseCashierShiftStatus.ShiftNotFound);
            }

            // 7. Đọc Entity sau khi đã khóa bản ghi.
            // Tránh dùng RowVersion cũ.
            var shift = await _db.CashierShifts
                .SingleAsync(
                    x => x.CashierShiftId == cashierShiftId &&
                         x.StoreId == store.StoreId &&
                         x.RegisterId == register.RegisterId,
                    cancellationToken);

            // 8. Chỉ hỗ trợ ca có các hóa đơn hoàn tất
            // với đúng một thanh toán CASH đã xác nhận.
            bool hasUnsupportedSales = await _db.Sales
                .AsNoTracking()
                .Where(s => s.CashierShiftId == shift.CashierShiftId)
                .AnyAsync(
                    s => s.SaleStatus != "COMPLETED" ||
                         _db.Payments.Count(p => p.SaleId == s.SaleId) != 1 ||
                         !_db.Payments.Any(p =>
                             p.SaleId == s.SaleId &&
                             p.PaymentMethod == "CASH" &&
                             p.PaymentStatus == "CONFIRMED" &&
                             p.Amount == s.GrandTotal),
                    cancellationToken);

            if (hasUnsupportedSales)
            {
                return new(CloseCashierShiftStatus.SalesPresent);
            }

            // 9. Tổng tiền mặt thực thu
            decimal confirmedCash = await (
                from s in _db.Sales.AsNoTracking()
                join p in _db.Payments.AsNoTracking()
                    on s.SaleId equals p.SaleId
                where s.CashierShiftId == shift.CashierShiftId
                      && s.SaleStatus == "COMPLETED"
                      && p.PaymentMethod == "CASH"
                      && p.PaymentStatus == "CONFIRMED"
                select (decimal?)p.Amount
            ).SumAsync(cancellationToken) ?? 0m;

            // 10. Tính tiền dự kiến cuối ca
            decimal expectedCashAmount = checked(
                shift.OpeningCashAmount + confirmedCash);

            var closedAt = DateTimeOffset.UtcNow;

            // 11. Ghi dữ liệu đóng ca
            shift.ExpectedCashAmount = expectedCashAmount;
            shift.CountedCashAmount = countedCashAmount;
            shift.ClosedByUserId = closedByUserId;
            shift.ClosedAt = closedAt;
            shift.ShiftStatus = "CLOSED";

            await _db.SaveChangesAsync(cancellationToken);

            // 12. Hoàn tất transaction
            await transaction.CommitAsync(cancellationToken);

            var response = new CloseCashierShiftResponseDto
            {
                CashierShiftId = shift.CashierShiftId,
                ShiftNumber = shift.ShiftNumber,
                StoreCode = store.StoreCode,
                RegisterCode = register.RegisterCode,
                ClosedByUserId = closedByUserId,
                OpeningCashAmount = shift.OpeningCashAmount,
                ExpectedCashAmount = expectedCashAmount,
                CountedCashAmount = countedCashAmount,
                DifferenceAmount =
                    countedCashAmount - expectedCashAmount,
                CurrencyCode = store.CurrencyCode,
                ClosedAt = closedAt,
                ShiftStatus = "CLOSED"
            };

            return new(
                CloseCashierShiftStatus.Success,
                response);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(CloseCashierShiftStatus.ConcurrencyConflict);
        }
        catch (SqlException ex) when (ex.Number == 1205)
        {
            return new(CloseCashierShiftStatus.ConcurrencyConflict);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sql &&
                  sql.Number == 1205)
        {
            return new(CloseCashierShiftStatus.ConcurrencyConflict);
        }
    }


}
