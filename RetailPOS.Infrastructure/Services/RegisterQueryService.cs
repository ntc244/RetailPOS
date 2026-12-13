
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Registers.DTOs;
using RetailPOS.Application.Registers.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class RegisterQueryService : IRegisterQueryService
{
    private readonly RetailPosDbContext _db;

    public RegisterQueryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<RegisterStatusDto>?>
        GetByStoreCodeAsync(
            string storeCode,
            CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra cửa hàng có tồn tại và đang hoạt động
        var store = await _db.Stores
            .AsNoTracking()
            .Where(s =>
                s.StoreCode == storeCode &&
                s.IsActive)
            .Select(s => new
            {
                s.StoreId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (store == null)
        {
            return null;
        }

        // 2. Truy vấn danh sách quầy thu ngân
        var registers = await _db.Registers
            .AsNoTracking()
            .Where(r => r.StoreId == store.StoreId)
            .OrderBy(r => r.RegisterCode)
            .Select(r => new RegisterStatusDto
            {
                RegisterId = r.RegisterId,

                RegisterCode = r.RegisterCode,

                RegisterName = r.RegisterName,

                IsActive = r.IsActive,

                // 3. Kiểm tra ca đang mở của quầy này
                HasOpenShift = _db.CashierShifts.Any(
                    shift =>
                        shift.StoreId == r.StoreId &&
                        shift.RegisterId == r.RegisterId &&
                        shift.ShiftStatus == "OPEN")
            })
            .ToListAsync(cancellationToken);

        return registers;
    }
}
