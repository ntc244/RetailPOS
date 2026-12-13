
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Controllers;

public sealed record CurrentCashierShiftResponseDto(
    int CashierShiftId,
    string ShiftNumber,
    string RegisterCode,
    string ShiftStatus
);

[ApiController]
[Route(
    "api/stores/{storeCode}/registers/{registerCode}/shifts")]
[Authorize(Policy = "StoreRead")]
public sealed class CurrentCashierShiftController
    : ControllerBase
{
    private readonly RetailPosDbContext _db;

    public CurrentCashierShiftController(
        RetailPosDbContext db)
    {
        _db = db;
    }

    [HttpGet("current")]
    [ProducesResponseType(
        typeof(CurrentCashierShiftResponseDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CurrentCashierShiftResponseDto>>
        GetCurrentShift(
            [FromRoute] string storeCode,
            [FromRoute] string registerCode,
            CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra cửa hàng gắn với JWT
        string? tokenStoreCode =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStoreCode,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // 2. Tìm ca đang OPEN tại đúng quầy
        var currentShift = await (
            from shift in _db.CashierShifts.AsNoTracking()

            join register in _db.Registers.AsNoTracking()
                on new
                {
                    shift.StoreId,
                    shift.RegisterId
                }
                equals new
                {
                    register.StoreId,
                    register.RegisterId
                }

            join store in _db.Stores.AsNoTracking()
                on shift.StoreId equals store.StoreId

            where store.StoreCode == storeCode
                  && store.IsActive
                  && register.RegisterCode == registerCode
                  && register.IsActive
                  && shift.ShiftStatus == "OPEN"

            select new CurrentCashierShiftResponseDto(
                shift.CashierShiftId,
                shift.ShiftNumber,
                register.RegisterCode,
                shift.ShiftStatus
            )
        ).SingleOrDefaultAsync(cancellationToken);

        // 3. Không có ca đang mở
        if (currentShift == null)
        {
            return NotFound(new
            {
                Message =
                    "No open shift found for this register."
            });
        }

        // 4. Trả ca đang hoạt động
        return Ok(currentShift);
    }
}
