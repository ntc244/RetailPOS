
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Controllers;

// DTO kết quả đối soát tiền mặt
public sealed record ShiftReconciliationResponseDto(
    int CashierShiftId,
    string ShiftNumber,
    string ShiftStatus,
    string StoreCode,
    string RegisterCode,
    string CurrencyCode,
    decimal OpeningCashAmount,
    int CashSaleCount,
    decimal CashSalesAmount,
    decimal ExpectedCashAmount
);

[ApiController]
[Route(
    "api/stores/{storeCode}/registers/{registerCode}/shifts/{cashierShiftId:long}/reconciliation")]
[Authorize(Policy = "StoreRead")]
public sealed class ShiftReconciliationController : ControllerBase
{
    private readonly RetailPosDbContext _db;

    public ShiftReconciliationController(
        RetailPosDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(ShiftReconciliationResponseDto),
        StatusCodes.Status200OK)]
    public async Task<ActionResult<ShiftReconciliationResponseDto>>
        GetReconciliation(
            string storeCode,
            string registerCode,
            long cashierShiftId,
            CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra cửa hàng thuộc JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (cashierShiftId < 1 ||
            cashierShiftId > int.MaxValue)
        {
            return BadRequest(new
            {
                message = "Invalid cashierShiftId."
            });
        }

        int shiftId = (int)cashierShiftId;

        // 2. Tìm đúng ca, quầy và cửa hàng
        var shiftInfo = await (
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

            where shift.CashierShiftId == shiftId
                && store.StoreCode == storeCode
                && register.RegisterCode == registerCode

            select new
            {
                shift.CashierShiftId,
                shift.ShiftNumber,
                shift.ShiftStatus,
                shift.OpeningCashAmount,

                shift.StoreId,
                shift.RegisterId,

                store.CurrencyCode
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (shiftInfo is null)
        {
            return NotFound(new
            {
                message = "Cashier shift not found."
            });
        }

        // 3. Chỉ tính thanh toán tiền mặt đã xác nhận,
        // thuộc hóa đơn COMPLETED của đúng ca
        var summary = await (
            from sale in _db.Sales.AsNoTracking()

            join payment in _db.Payments.AsNoTracking()
                on sale.SaleId equals payment.SaleId

            where sale.CashierShiftId == shiftId
                && sale.StoreId == shiftInfo.StoreId
                && sale.RegisterId == shiftInfo.RegisterId
                && sale.SaleStatus == "COMPLETED"
                && payment.PaymentMethod == "CASH"
                && payment.PaymentStatus == "CONFIRMED"

            group new
            {
                sale.SaleId,
                payment.Amount
            }
            by 1 into g

            select new
            {
                CashSaleCount = g
                    .Select(x => x.SaleId)
                    .Distinct()
                    .Count(),

                CashSalesAmount =
                    g.Sum(x => x.Amount)
            }
        ).SingleOrDefaultAsync(cancellationToken);

        int cashSaleCount =
            summary?.CashSaleCount ?? 0;

        decimal cashSalesAmount =
            summary?.CashSalesAmount ?? 0m;

        // 4. Tiền mặt dự kiến trong ngăn kéo
        decimal expectedCashAmount =
            shiftInfo.OpeningCashAmount +
            cashSalesAmount;

        // 5. Trả dữ liệu cho Angular
        return Ok(new ShiftReconciliationResponseDto(
            shiftInfo.CashierShiftId,
            shiftInfo.ShiftNumber,
            shiftInfo.ShiftStatus,
            storeCode,
            registerCode,
            shiftInfo.CurrencyCode,
            shiftInfo.OpeningCashAmount,
            cashSaleCount,
            cashSalesAmount,
            expectedCashAmount
        ));
    }
}
