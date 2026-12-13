
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Sales.DTOs;
using RetailPOS.Application.Sales.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/sales")]
[Authorize(Policy = "StoreRead")]
public sealed class SalesHistoryController : ControllerBase
{
    private readonly ISaleQueryService _saleQueryService;
    private readonly RetailPosDbContext _db;

    public SalesHistoryController(
        ISaleQueryService saleQueryService,
        RetailPosDbContext db)
    {
        _saleQueryService = saleQueryService;
        _db = db;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(List<SaleSummaryDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<SaleSummaryDto>>>
        GetRecentSales(
            [FromRoute] string storeCode,
            [FromQuery] int take = 20,
            CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra tham số
        if (take < 1 || take > 100)
        {
            return BadRequest(new
            {
                Message = "take must be between 1 and 100."
            });
        }

        // 2. Đọc UserId từ JWT
        if (!int.TryParse(
                User.FindFirst("sub")?.Value,
                out int userId))
        {
            return Forbid();
        }

        // 3. Kiểm tra cửa hàng có tồn tại
        bool storeExists = await _db.Stores
            .AsNoTracking()
            .AnyAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (!storeExists)
        {
            return NotFound(new
            {
                Message = "Store not found."
            });
        }

        // 4. Kiểm tra quyền ADMIN hoặc MANAGER
        // tại chính cửa hàng đang được yêu cầu.
        bool canViewHistory = await (
            from access in _db.UserStoreRoles.AsNoTracking()

            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId

            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId

            join store in _db.Stores.AsNoTracking()
                on access.StoreId equals store.StoreId

            where access.UserId == userId
                  && store.StoreCode == storeCode
                  && store.IsActive
                  && user.IsActive
                  && role.IsActive
                  && (
                      role.RoleCode == "ADMIN" ||
                      role.RoleCode == "MANAGER"
                  )

            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!canViewHistory)
        {
            return Forbid();
        }

        // 5. Lấy danh sách hóa đơn
        var sales = await _saleQueryService
            .GetRecentSalesAsync(
                storeCode,
                take,
                cancellationToken);

        if (sales == null)
        {
            return NotFound(new
            {
                Message = "Store not found."
            });
        }

        // 6. Trả kết quả
        return Ok(sales);
    }

    [HttpGet("search")]
    [ProducesResponseType(
        typeof(SaleHistoryPageDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SaleHistoryPageDto>> SearchSales(
        [FromRoute] string storeCode,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? saleNumber = null,
        [FromQuery] string? registerCode = null,
        [FromQuery] int? cashierShiftId = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra tham số
        if (page < 1 || pageSize < 1 || pageSize > 100)
        {
            return BadRequest(new
            {
                Message = "Invalid page or pageSize."
            });
        }

        long skip = ((long)page - 1) * pageSize;

        if (skip > int.MaxValue)
        {
            return BadRequest(new
            {
                Message = "Page number is too large."
            });
        }

        if (cashierShiftId.HasValue &&
            cashierShiftId.Value < 1)
        {
            return BadRequest(new
            {
                Message = "Invalid cashierShiftId."
            });
        }

        if (fromDate.HasValue && toDate.HasValue &&
            fromDate.Value > toDate.Value)
        {
            return BadRequest(new
            {
                Message = "fromDate must not exceed toDate."
            });
        }

        if (toDate == DateOnly.MaxValue)
        {
            return BadRequest(new
            {
                Message = "toDate is out of supported range."
            });
        }

        if (saleNumber?.Length > 50)
        {
            return BadRequest(new
            {
                Message = "saleNumber is too long."
            });
        }

        // 2. Đọc người dùng
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 3. Xác thực cửa hàng trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // 4. Kiểm tra cửa hàng
        bool storeExists = await _db.Stores
            .AsNoTracking()
            .AnyAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (!storeExists)
            return NotFound();

        // 5. Giữ nguyên quyền ADMIN hoặc MANAGER
        bool canViewHistory = await (
            from access in _db.UserStoreRoles.AsNoTracking()

            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId

            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId

            join store in _db.Stores.AsNoTracking()
                on access.StoreId equals store.StoreId

            where access.UserId == userId
                  && store.StoreCode == storeCode
                  && store.IsActive
                  && user.IsActive
                  && role.IsActive
                  && (
                      role.RoleCode == "ADMIN" ||
                      role.RoleCode == "MANAGER"
                  )

            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!canViewHistory)
            return Forbid();

        // 6. Tạo điều kiện tìm kiếm
        var search = new SaleHistorySearchDto
        {
            Page = page,
            PageSize = pageSize,
            SaleNumber = saleNumber,
            RegisterCode = registerCode,
            CashierShiftId = cashierShiftId,
            FromDate = fromDate,
            ToDate = toDate
        };

        // 7. Gọi Application Service
        var result = await _saleQueryService.SearchSalesAsync(
            storeCode,
            search,
            cancellationToken);

        if (result == null)
            return NotFound();

        return Ok(result);
    }


    [HttpGet("{saleId:int:min(1)}")]
    [ProducesResponseType(
        typeof(SaleDetailDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SaleDetailDto>> GetSaleDetail(
        [FromRoute] string storeCode,
        [FromRoute] int saleId,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Xác định người dùng
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 2. Kiểm tra quyền xem lịch sử tại cửa hàng
        bool canViewHistory = await (
            from access in _db.UserStoreRoles.AsNoTracking()

            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId

            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId

            join store in _db.Stores.AsNoTracking()
                on access.StoreId equals store.StoreId

            where access.UserId == userId
                  && store.StoreCode == storeCode
                  && store.IsActive
                  && user.IsActive
                  && role.IsActive
                  && (
                      role.RoleCode == "ADMIN" ||
                      role.RoleCode == "MANAGER"
                  )

            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);

        if (!canViewHistory)
        {
            return Forbid();
        }

        // 3. Lấy chi tiết hóa đơn
        var sale = await _saleQueryService.GetSaleDetailAsync(
            storeCode,
            saleId,
            cancellationToken);

        if (sale == null)
        {
            return NotFound(new
            {
                Message = "Sale not found."
            });
        }

        return Ok(sale);
    }

}
