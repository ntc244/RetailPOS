using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;
using RetailPOS.Domain.Entities;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class SupplierService : ISupplierService
{
    private readonly RetailPosDbContext _db;

    public SupplierService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, IReadOnlyList<SupplierResponseDto>? Data)> GetListAsync(
        string storeCode,
        int userId,
        bool? isActive = null,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0)
        {
            return (false, "BAD_REQUEST", "Invalid supplier query request.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, userId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can view suppliers.", null);
        }

        var query = _db.Suppliers.AsNoTracking();

        if (isActive.HasValue)
        {
            query = query.Where(s => s.IsActive == isActive.Value);
        }

        string? keyword = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (keyword is not null)
        {
            query = query.Where(s =>
                s.SupplierCode.Contains(keyword) ||
                s.SupplierName.Contains(keyword) ||
                (s.Phone != null && s.Phone.Contains(keyword)));
        }

        var list = await query
            .OrderBy(s => s.SupplierName)
            .ThenBy(s => s.SupplierId)
            .Select(s => new SupplierResponseDto
            {
                SupplierId = s.SupplierId,
                SupplierCode = s.SupplierCode,
                SupplierName = s.SupplierName,
                ContactName = s.ContactName,
                Phone = s.Phone,
                Email = s.Email,
                Address = s.Address,
                IsActive = s.IsActive,
                CreatedAt = s.CreatedAt,
                UpdatedAt = s.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        return (true, "OK", null, list);
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateSupplierRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || userId <= 0 || request is null)
        {
            return (false, "BAD_REQUEST", "Invalid create supplier request.", null);
        }

        string code = (request.SupplierCode ?? string.Empty).Trim().ToUpperInvariant();
        string name = (request.SupplierName ?? string.Empty).Trim();
        string? contactName = string.IsNullOrWhiteSpace(request.ContactName) ? null : request.ContactName.Trim();
        string? phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        string? email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        string? address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        if (string.IsNullOrWhiteSpace(code) || code.Length > 40 ||
            string.IsNullOrWhiteSpace(name) || name.Length > 200 ||
            (contactName?.Length ?? 0) > 150 ||
            (phone?.Length ?? 0) > 30 ||
            (email?.Length ?? 0) > 150 ||
            (address?.Length ?? 0) > 300)
        {
            return (false, "BAD_REQUEST", "Supplier fields exceed allowed length or are missing.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, userId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can create suppliers.", null);
        }

        bool exists = await _db.Suppliers
            .AsNoTracking()
            .AnyAsync(s => s.SupplierCode == code, cancellationToken);

        if (exists)
        {
            return (false, "CONFLICT", $"SupplierCode '{code}' already exists.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();
                DateTimeOffset now = DateTimeOffset.UtcNow;

                var supplier = new Supplier
                {
                    SupplierCode = code,
                    SupplierName = name,
                    ContactName = contactName,
                    Phone = phone,
                    Email = email,
                    Address = address,
                    IsActive = true,
                    CreatedAt = now
                };

                _db.Suppliers.Add(supplier);

                try
                {
                    await _db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    return (false, "CONFLICT", $"SupplierCode '{code}' already exists.", null);
                }

                return (true, "OK", null, MapToDto(supplier));
            });
    }

    public async Task<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)> UpdateAsync(
        string storeCode,
        int supplierId,
        int userId,
        UpdateSupplierRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storeCode) || supplierId <= 0 || userId <= 0 || request is null)
        {
            return (false, "BAD_REQUEST", "Invalid update supplier request.", null);
        }

        string name = (request.SupplierName ?? string.Empty).Trim();
        string? contactName = string.IsNullOrWhiteSpace(request.ContactName) ? null : request.ContactName.Trim();
        string? phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        string? email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        string? address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();

        if (string.IsNullOrWhiteSpace(name) || name.Length > 200 ||
            (contactName?.Length ?? 0) > 150 ||
            (phone?.Length ?? 0) > 30 ||
            (email?.Length ?? 0) > 150 ||
            (address?.Length ?? 0) > 300)
        {
            return (false, "BAD_REQUEST", "Supplier fields exceed allowed length or are missing.", null);
        }

        var store = await _db.Stores
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.StoreCode == storeCode && s.IsActive, cancellationToken);

        if (store is null)
        {
            return (false, "NOT_FOUND", "Store not found.", null);
        }

        if (!await HasStoreManagerRoleAsync(store.StoreId, userId, cancellationToken))
        {
            return (false, "FORBIDDEN", "Only ADMIN or MANAGER can update suppliers.", null);
        }

        var strategy = _db.Database.CreateExecutionStrategy();

        return await strategy.ExecuteAsync<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)>(
            async () =>
            {
                _db.ChangeTracker.Clear();

                var supplier = await _db.Suppliers
                    .SingleOrDefaultAsync(s => s.SupplierId == supplierId, cancellationToken);

                if (supplier is null)
                {
                    return (false, "NOT_FOUND", "Supplier not found.", null);
                }

                supplier.SupplierName = name;
                supplier.ContactName = contactName;
                supplier.Phone = phone;
                supplier.Email = email;
                supplier.Address = address;
                supplier.IsActive = request.IsActive;
                supplier.UpdatedAt = DateTimeOffset.UtcNow;

                try
                {
                    await _db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateConcurrencyException)
                {
                    return (false, "CONFLICT", "Concurrent update conflict while updating supplier.", null);
                }

                return (true, "OK", null, MapToDto(supplier));
            });
    }

    private async Task<bool> HasStoreManagerRoleAsync(
        int storeId,
        int userId,
        CancellationToken cancellationToken)
    {
        return await (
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

    private static SupplierResponseDto MapToDto(Supplier s) => new()
    {
        SupplierId = s.SupplierId,
        SupplierCode = s.SupplierCode,
        SupplierName = s.SupplierName,
        ContactName = s.ContactName,
        Phone = s.Phone,
        Email = s.Email,
        Address = s.Address,
        IsActive = s.IsActive,
        CreatedAt = s.CreatedAt,
        UpdatedAt = s.UpdatedAt
    };
}