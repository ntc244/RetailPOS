
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route(
    "api/stores/{storeCode}/registers/{registerCode}/shifts/{cashierShiftId:long}/sales")]
[Authorize(Policy = "StoreRead")]
public sealed class SaleRecoveryController : ControllerBase
{
    private readonly RetailPosDbContext _db;

    public SaleRecoveryController(RetailPosDbContext db)
    {
        _db = db;
    }

    [HttpGet("by-request/{checkoutRequestId:guid}")]
    public async Task<IActionResult> GetByCheckoutRequest(
        string storeCode,
        string registerCode,
        long cashierShiftId,
        Guid checkoutRequestId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra tài khoản và cửa hàng trong JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // 2. Xác định cửa hàng và quầy
        var register = await (
            from r in _db.Registers.AsNoTracking()
            join s in _db.Stores.AsNoTracking()
                on r.StoreId equals s.StoreId
            where s.StoreCode == storeCode
                && r.RegisterCode == registerCode
                && s.IsActive
                && r.IsActive
            select new
            {
                s.StoreId,
                r.RegisterId
            }
        ).SingleOrDefaultAsync(cancellationToken);

        if (register is null)
            return NotFound();

        string requestKey =
            checkoutRequestId.ToString("D");

        // 3. Tìm hóa đơn theo request gốc.
        // Chỉ người tạo hóa đơn được tra cứu trong API này.
        var sale = await _db.Sales
            .AsNoTracking()
            .Where(s =>
                s.StoreId == register.StoreId &&
                s.RegisterId == register.RegisterId &&
                s.CashierShiftId == cashierShiftId &&
                s.CreatedByUserId == userId &&
                s.CheckoutRequestId == requestKey)
            .SingleOrDefaultAsync(cancellationToken);

        if (sale is null)
        {
            return NotFound(new
            {
                message =
                    "No matching sale found for this request."
            });
        }

        // 4. Lấy thanh toán tiền mặt tương ứng
        var payment = await _db.Payments
            .AsNoTracking()
            .Where(p =>
                p.SaleId == sale.SaleId &&
                p.PaymentRequestId == "CASH-" + requestKey)
            .SingleOrDefaultAsync(cancellationToken);

        if (payment is null)
        {
            return Conflict(new
            {
                message =
                    "Sale exists but payment requires reconciliation."
            });
        }

        // 5. Lấy các dòng sản phẩm của hóa đơn
        var items = await _db.SaleItems
            .AsNoTracking()
            .Where(i => i.SaleId == sale.SaleId)
            .OrderBy(i => i.LineNumber)
            .Select(i => new
            {
                productId = i.ProductId,
                sku = i.SKUAtSale,
                productName = i.ProductNameAtSale,
                unitName = i.UnitNameAtSale,
                quantity = i.Quantity,
                unitPrice = i.UnitPrice,
                discountAmount = i.DiscountAmount,
                taxAmount = i.TaxAmount,
                lineTotal = i.LineTotal
            })
            .ToListAsync(cancellationToken);

        // 6. Trả hóa đơn gốc, không tạo giao dịch mới
        return Ok(new
        {
            saleId = sale.SaleId,
            saleNumber = sale.SaleNumber,
            checkoutRequestId = sale.CheckoutRequestId,

            storeCode,
            registerCode,
            cashierShiftId = sale.CashierShiftId,

            currencyCode = sale.CurrencyCode,
            soldAt = sale.SoldAt,

            subtotal = sale.Subtotal,
            discountTotal = sale.DiscountTotal,
            taxTotal = sale.TaxTotal,
            grandTotal = sale.GrandTotal,

            saleStatus = sale.SaleStatus,

            paymentMethod = payment.PaymentMethod,
            paymentStatus = payment.PaymentStatus,
            cashTendered = payment.CashTendered ?? 0m,
            changeGiven = payment.ChangeGiven ?? 0m,

            items
        });
    }
}
