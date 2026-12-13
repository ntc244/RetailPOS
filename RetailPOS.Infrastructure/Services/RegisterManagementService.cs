using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Registers.DTOs;
using RetailPOS.Application.Registers.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class RegisterManagementService : IRegisterManagementService
{
    private readonly RetailPosDbContext _db;
    private readonly IAuditLogWriter _auditLog;

    public RegisterManagementService(RetailPosDbContext db, IAuditLogWriter auditLog)
    {
        _db = db;
        _auditLog = auditLog;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, RegisterDetailDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateRegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string normalizedCode = (request.RegisterCode ?? string.Empty).Trim().ToUpperInvariant();
        string normalizedName = (request.RegisterName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(storeCode) ||
            userId <= 0 ||
            string.IsNullOrWhiteSpace(normalizedCode) ||
            string.IsNullOrWhiteSpace(normalizedName))
        {
            return (false, "BAD_REQUEST", "Store code, register code, and register name are required.", null);
        }

        if (normalizedCode.Length > 32 || normalizedName.Length > 100)
        {
            return (false, "BAD_REQUEST", "Register code or name exceeds maximum length.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await HasAdminOrManagerRoleAsync(userId, store.StoreId, cancellationToken);
        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can manage registers.", null);
        }

        bool duplicateCode = await _db.Registers
            .AsNoTracking()
            .AnyAsync(r => r.StoreId == store.StoreId && r.RegisterCode == normalizedCode, cancellationToken);

        if (duplicateCode)
        {
            return (false, "CONFLICT", $"Register code '{normalizedCode}' already exists in this store.", null);
        }

        var register = new Register
        {
            StoreId = store.StoreId,
            RegisterCode = normalizedCode,
            RegisterName = normalizedName,
            IsActive = true
        };

        _db.Registers.Add(register);
        await _db.SaveChangesAsync(cancellationToken);
        await _auditLog.WriteAsync(
            store.StoreId,
            userId,
            "REGISTER_CREATED",
            "Register",
            register.RegisterId.ToString(),
            "SUCCESS",
            new { register.RegisterCode, register.RegisterName },
            cancellationToken);
        return (true, "OK", null, new RegisterDetailDto
        {
            RegisterId = register.RegisterId,
            StoreCode = store.StoreCode,
            RegisterCode = register.RegisterCode,
            RegisterName = register.RegisterName,
            IsActive = register.IsActive,
            HasOpenShift = false
        });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, RegisterDetailDto? Data)> UpdateAsync(
        string storeCode,
        int registerId,
        int userId,
        UpdateRegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        string normalizedName = (request.RegisterName ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(storeCode) ||
            registerId <= 0 ||
            userId <= 0 ||
            string.IsNullOrWhiteSpace(normalizedName))
        {
            return (false, "BAD_REQUEST", "Invalid register update request.", null);
        }

        if (normalizedName.Length > 100)
        {
            return (false, "BAD_REQUEST", "Register name exceeds maximum length.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        bool isAuthorized = await HasAdminOrManagerRoleAsync(userId, store.StoreId, cancellationToken);
        if (!isAuthorized)
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can manage registers.", null);
        }

        var register = await _db.Registers
            .SingleOrDefaultAsync(r => r.RegisterId == registerId && r.StoreId == store.StoreId, cancellationToken);

        if (register is null)
        {
            return (false, "NOT_FOUND", "Register not found in this store.", null);
        }

        register.RegisterName = normalizedName;
        register.IsActive = request.IsActive;

        await _db.SaveChangesAsync(cancellationToken);

        await _auditLog.WriteAsync(
            store.StoreId,
            userId,
            "REGISTER_UPDATED",
            "Register",
            register.RegisterId.ToString(),
            "SUCCESS",
            new { register.RegisterCode, register.RegisterName, register.IsActive },
            cancellationToken);

        bool hasOpenShift = await _db.CashierShifts
              .AsNoTracking()
            .AnyAsync(s => s.RegisterId == register.RegisterId && s.ClosedAt == null, cancellationToken);

        return (true, "OK", null, new RegisterDetailDto
        {
            RegisterId = register.RegisterId,
            StoreCode = store.StoreCode,
            RegisterCode = register.RegisterCode,
            RegisterName = register.RegisterName,
            IsActive = register.IsActive,
            HasOpenShift = hasOpenShift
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