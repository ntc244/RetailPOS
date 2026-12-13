
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Reports.DTOs;
using RetailPOS.Application.Reports.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/reports")]
[Authorize(Policy = "StoreRead")]
public sealed class RevenueReportsController : ControllerBase
{
    private readonly IRevenueReportService _reportService;
    private readonly RetailPosDbContext _db;

    public RevenueReportsController(
        IRevenueReportService reportService,
        RetailPosDbContext db)
    {
        _reportService = reportService;
        _db = db;
    }

    [HttpGet("revenue")]
    [ProducesResponseType(
        typeof(RevenueReportDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RevenueReportDto>>
        GetRevenueReport(
            [FromRoute] string storeCode,
            [FromQuery] DateOnly? fromDate,
            [FromQuery] DateOnly? toDate,
            CancellationToken cancellationToken)
    {
        // Không cho trình duyệt cache báo cáo
        Response.Headers.CacheControl = "no-store";

        // 1. Kiểm tra người dùng đăng nhập
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 2. Kiểm tra quyền tại cửa hàng
        // Chỉ ADMIN và MANAGER được xem doanh thu
        bool canViewRevenue = await (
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

        if (!canViewRevenue)
        {
            return Forbid();
        }

        // 3. Kiểm tra tham số ngày
        if (!fromDate.HasValue || !toDate.HasValue)
        {
            return BadRequest(new
            {
                Message = "fromDate and toDate are required."
            });
        }

        DateOnly start = fromDate.Value;
        DateOnly end = toDate.Value;

        int dayCount = end.DayNumber - start.DayNumber + 1;

        if (dayCount < 1 ||
            dayCount > 31 ||
            end == DateOnly.MaxValue)
        {
            return BadRequest(new
            {
                Message = "Report period must be " +
                          "between 1 and 31 days."
            });
        }

        // 4. Kiểm tra cấu hình múi giờ hiện hỗ trợ
        if (!storeCode.StartsWith(
                "TW-", StringComparison.OrdinalIgnoreCase)
            &&
            !storeCode.StartsWith(
                "VN-", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                Message = "Store time zone is not configured."
            });
        }

        // 5. Gọi Service tính doanh thu
        var report = await _reportService
            .GetRevenueReportAsync(
                storeCode,
                start,
                end,
                cancellationToken);

        if (report == null)
        {
            return NotFound(new
            {
                Message = "Store not found."
            });
        }

        // 6. Trả báo cáo
        return Ok(report);
    }


    [HttpGet("revenue/breakdown")]
    [ProducesResponseType(
        typeof(RevenueBreakdownReportDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RevenueBreakdownReportDto>>
        GetRevenueBreakdown(
            [FromRoute] string storeCode,
            [FromQuery] DateOnly? fromDate,
            [FromQuery] DateOnly? toDate,
            CancellationToken cancellationToken)
    {
        // 1. Không lưu báo cáo trong browser cache
        Response.Headers.CacheControl = "no-store";

        // 2. Lấy UserId từ JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 3. Kiểm tra quyền ADMIN/MANAGER
        // tại đúng cửa hàng được yêu cầu
        bool canViewRevenue = await (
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

        if (!canViewRevenue)
        {
            return Forbid();
        }

        // 4. Kiểm tra hai tham số ngày
        if (!fromDate.HasValue || !toDate.HasValue)
        {
            return BadRequest(new
            {
                Message = "fromDate and toDate are required."
            });
        }

        DateOnly start = fromDate.Value;
        DateOnly end = toDate.Value;

        // 5. Giới hạn khoảng báo cáo tối đa 31 ngày
        int dayCount = end.DayNumber - start.DayNumber + 1;

        if (dayCount < 1 ||
            dayCount > 31 ||
            end == DateOnly.MaxValue)
        {
            return BadRequest(new
            {
                Message = "Report period must be " +
                          "between 1 and 31 days."
            });
        }

        // 6. Kiểm tra múi giờ hiện hỗ trợ
        if (!storeCode.StartsWith(
                "TW-", StringComparison.OrdinalIgnoreCase)
            &&
            !storeCode.StartsWith(
                "VN-", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new
            {
                Message = "Store time zone is not configured."
            });
        }

        // 7. Lấy báo cáo thực tế từ Service
        var report = await _reportService
            .GetRevenueBreakdownAsync(
                storeCode,
                start,
                end,
                cancellationToken);

        if (report == null)
        {
            return NotFound(new
            {
                Message = "Store not found."
            });
        }

        // 8. Trả dữ liệu báo cáo
        return Ok(report);
    }

}
