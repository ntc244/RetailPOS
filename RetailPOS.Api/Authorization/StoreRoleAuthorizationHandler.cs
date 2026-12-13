
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Api.Authorization;

public sealed class StoreRoleAuthorizationHandler
    : AuthorizationHandler<StoreRoleRequirement>
{
    private readonly RetailPosDbContext _db;

    public StoreRoleAuthorizationHandler(
        RetailPosDbContext db)
    {
        _db = db;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        StoreRoleRequirement requirement)
    {
        // 1. Chỉ xử lý request đã xác thực
        if (context.User.Identity?.IsAuthenticated != true)
        {
            return;
        }

        if (context.Resource is not HttpContext http)
        {
            return;
        }

        // 2. Đọc UserId và StoreCode từ JWT
        var userIdValue =
            context.User.FindFirst("sub")?.Value;

        var tokenStoreCode =
            context.User.FindFirst("store_code")?.Value;

        if (!int.TryParse(userIdValue, out var userId))
        {
            return;
        }

        // 3. Đọc cửa hàng đang được yêu cầu
        var routeStoreCode =
            http.Request.RouteValues["storeCode"]?.ToString();

        if (string.IsNullOrWhiteSpace(routeStoreCode) ||
            string.IsNullOrWhiteSpace(tokenStoreCode))
        {
            return;
        }

        // JWT chỉ được sử dụng tại đúng cửa hàng
        if (!string.Equals(
            tokenStoreCode,
            routeStoreCode,
            StringComparison.Ordinal))
        {
            return;
        }

        // 4. Kiểm tra quyền hiện tại trong SQL Server
        var allowedRoles = requirement.AllowedRoles;

        var hasPermission = await (
            from assignment in _db.UserStoreRoles.AsNoTracking()

            join user in _db.Users.AsNoTracking()
                on assignment.UserId equals user.UserId

            join store in _db.Stores.AsNoTracking()
                on assignment.StoreId equals store.StoreId

            join role in _db.Roles.AsNoTracking()
                on assignment.RoleId equals role.RoleId

            where assignment.UserId == userId
                && user.IsActive
                && store.IsActive
                && store.StoreCode == routeStoreCode
                && role.IsActive
                && allowedRoles.Contains(role.RoleCode)

            select assignment.UserStoreRoleId
        ).AnyAsync(http.RequestAborted);

        // 5. Chỉ cấp quyền khi dữ liệu hợp lệ
        if (hasPermission)
        {
            context.Succeed(requirement);
        }
    }
}
