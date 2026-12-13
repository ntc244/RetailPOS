using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Users.DTOs;
using RetailPOS.Application.Users.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class UserManagementService : IUserManagementService
{
    private static readonly string[] AllowedRoles = ["ADMIN", "MANAGER", "CASHIER"];

    private readonly RetailPosDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    public UserManagementService(
        RetailPosDbContext db,
        IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _passwordHasher = passwordHasher;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, IReadOnlyList<StoreUserDto>? Data)> GetStoreUsersAsync(
        string storeCode,
        int actingUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || actingUserId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid store or user request.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await HasAdminOrManagerRoleAsync(actingUserId, store.StoreId, cancellationToken);
        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can view store users.", null);
        }

        var users = await (
            from usr in _db.UserStoreRoles.AsNoTracking()
            join u in _db.Users.AsNoTracking()
                on usr.UserId equals u.UserId
            join r in _db.Roles.AsNoTracking()
                on usr.RoleId equals r.RoleId
            where usr.StoreId == store.StoreId
                  && r.IsActive
            orderby u.UserId
            select new StoreUserDto
            {
                UserId = u.UserId,
                UserName = u.UserName,
                DisplayName = u.DisplayName,
                Email = u.Email,
                IsActive = u.IsActive,
                StoreCode = store.StoreCode,
                RoleCode = r.RoleCode,
                RoleName = r.RoleName,
                AssignedAt = usr.AssignedAt
            }
        ).ToListAsync(cancellationToken);

        return (true, "OK", null, users);
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StoreUserDto? Data)> CreateStoreUserAsync(
        string storeCode,
        int actingUserId,
        CreateStoreUserRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string userName = (request.UserName ?? string.Empty).Trim();
        string displayName = (request.DisplayName ?? string.Empty).Trim();
        string email = (request.Email ?? string.Empty).Trim();
        string password = request.Password ?? string.Empty;
        string roleCode = (request.RoleCode ?? string.Empty).Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(storeCode) ||
            actingUserId <= 0 ||
            string.IsNullOrWhiteSpace(userName) ||
            string.IsNullOrWhiteSpace(displayName) ||
            string.IsNullOrWhiteSpace(password) ||
            !AllowedRoles.Contains(roleCode))
        {
            return (false, "BAD_REQUEST", "Valid username, display name, password, and role (ADMIN/MANAGER/CASHIER) are required.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await HasAdminOrManagerRoleAsync(actingUserId, store.StoreId, cancellationToken);
        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can create store users.", null);
        }

        bool userExists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u =>
                u.UserName == userName ||
                (!string.IsNullOrEmpty(email) && u.Email == email),
                cancellationToken);

        if (userExists)
        {
            return (false, "CONFLICT", "Username or email already exists.", null);
        }

        var role = await _db.Roles
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.RoleCode == roleCode && r.IsActive, cancellationToken);

        if (role is null)
        {
            return (false, "NOT_FOUND", $"Role '{roleCode}' not found.", null);
        }

        var now = DateTimeOffset.UtcNow;

        var user = new User
        {
            UserName = userName,
            DisplayName = displayName,
            Email = email,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, password);

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        var assignment = new UserStoreRole
        {
            UserId = user.UserId,
            RoleId = role.RoleId,
            StoreId = store.StoreId,
            AssignedAt = now,
            AssignedByUserId = actingUserId
        };

        _db.UserStoreRoles.Add(assignment);
        await _db.SaveChangesAsync(cancellationToken);

        return (true, "OK", null, new StoreUserDto
        {
            UserId = user.UserId,
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            Email = user.Email,
            IsActive = user.IsActive,
            StoreCode = store.StoreCode,
            RoleCode = role.RoleCode,
            RoleName = role.RoleName,
            AssignedAt = assignment.AssignedAt
        });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, StoreUserDto? Data)> UpdateStoreUserAsync(
        string storeCode,
        int targetUserId,
        int actingUserId,
        UpdateStoreUserRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string displayName = (request.DisplayName ?? string.Empty).Trim();
        string email = (request.Email ?? string.Empty).Trim();
        string roleCode = (request.RoleCode ?? string.Empty).Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(storeCode) ||
            targetUserId <= 0 ||
            actingUserId <= 0 ||
            string.IsNullOrWhiteSpace(displayName) ||
            !AllowedRoles.Contains(roleCode))
        {
            return (false, "BAD_REQUEST", "Valid display name, role (ADMIN/MANAGER/CASHIER), and active status are required.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await HasAdminOrManagerRoleAsync(actingUserId, store.StoreId, cancellationToken);
        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can update store users.", null);
        }

        var role = await _db.Roles
            .AsNoTracking()
            .SingleOrDefaultAsync(r => r.RoleCode == roleCode && r.IsActive, cancellationToken);

        if (role is null)
        {
            return (false, "NOT_FOUND", $"Role '{roleCode}' not found.", null);
        }

        var user = await _db.Users
            .SingleOrDefaultAsync(u => u.UserId == targetUserId, cancellationToken);

        var assignment = await _db.UserStoreRoles
            .SingleOrDefaultAsync(usr => usr.UserId == targetUserId && usr.StoreId == store.StoreId, cancellationToken);

        if (user is null || assignment is null)
        {
            return (false, "NOT_FOUND", "User assignment not found in this store.", null);
        }

        user.DisplayName = displayName;
        user.Email = email;
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTimeOffset.UtcNow;

        assignment.RoleId = role.RoleId;
        assignment.AssignedByUserId = actingUserId;

        await _db.SaveChangesAsync(cancellationToken);

        return (true, "OK", null, new StoreUserDto
        {
            UserId = user.UserId,
            UserName = user.UserName,
            DisplayName = user.DisplayName,
            Email = user.Email,
            IsActive = user.IsActive,
            StoreCode = store.StoreCode,
            RoleCode = role.RoleCode,
            RoleName = role.RoleName,
            AssignedAt = assignment.AssignedAt
        });
    }

    private Task<bool> HasAdminOrManagerRoleAsync(int userId, int storeId, CancellationToken cancellationToken)
    {
        return (
            from access in _db.UserStoreRoles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on access.UserId equals user.UserId
            join role in _db.Roles.AsNoTracking()
                on access.RoleId equals role.RoleId
            where access.UserId == userId
                  && access.StoreId == storeId
                  && user.IsActive
                  && role.IsActive
                  && (role.RoleCode == "ADMIN" || role.RoleCode == "MANAGER")
            select access.UserStoreRoleId
        ).AnyAsync(cancellationToken);
    }
}