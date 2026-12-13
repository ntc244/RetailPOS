using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public interface ISupplierService
{
    Task<(bool Ok, string ErrorCode, string? Message, IReadOnlyList<SupplierResponseDto>? Data)> GetListAsync(
        string storeCode,
        int userId,
        bool? isActive = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateSupplierRequestDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, SupplierResponseDto? Data)> UpdateAsync(
        string storeCode,
        int supplierId,
        int userId,
        UpdateSupplierRequestDto request,
        CancellationToken cancellationToken = default);
}