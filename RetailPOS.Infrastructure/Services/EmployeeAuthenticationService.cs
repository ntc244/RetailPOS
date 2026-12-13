
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Authentication.DTOs;
using RetailPOS.Application.Authentication.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class EmployeeAuthenticationService
    : IEmployeeAuthenticationService
{
    private readonly RetailPosDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    public EmployeeAuthenticationService(
        RetailPosDbContext db,
        IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<AuthenticatedEmployeeDto?>
        ValidateCredentialsAsync(
            string userName,
            string password,
            string storeCode,
            CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra dữ liệu đầu vào
        if (string.IsNullOrWhiteSpace(userName) ||
            string.IsNullOrWhiteSpace(password) ||
            string.IsNullOrWhiteSpace(storeCode))
        {
            return null;
        }

        // 2. Tìm nhân viên đang hoạt động
        var user = await _db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                u => u.UserName == userName && u.IsActive,
                cancellationToken);

        if (user == null)
        {
            return null;
        }

        // 3. Xác minh mật khẩu
        var passwordResult =
            _passwordHasher.VerifyHashedPassword(
                user,
                user.PasswordHash,
                password);

        if (passwordResult == PasswordVerificationResult.Failed)
        {
            return null;
        }

        // 4. Lấy quyền của nhân viên tại cửa hàng
        var roleCodes = await (
            from assignment in _db.UserStoreRoles.AsNoTracking()

            join role in _db.Roles.AsNoTracking()
                on assignment.RoleId equals role.RoleId

            join store in _db.Stores.AsNoTracking()
                on assignment.StoreId equals store.StoreId

            where assignment.UserId == user.UserId
                  && store.StoreCode == storeCode
                  && store.IsActive
                  && role.IsActive

            select role.RoleCode
        )
        .Distinct()
        .ToListAsync(cancellationToken);

        // Không được phân quyền tại cửa hàng này
        if (roleCodes.Count == 0)
        {
            return null;
        }

        // 5. Trả về thông tin nhân viên
        return new AuthenticatedEmployeeDto
        {
            UserId = user.UserId,
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            StoreCode = storeCode,
            RoleCodes = roleCodes
        };
    }
}
