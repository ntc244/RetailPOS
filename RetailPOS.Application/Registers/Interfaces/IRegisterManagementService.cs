using RetailPOS.Application.Registers.DTOs;

namespace RetailPOS.Application.Registers.Interfaces;

public interface IRegisterManagementService
{
    Task<(bool Ok, string ErrorCode, string? Message, RegisterDetailDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateRegisterRequestDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, RegisterDetailDto? Data)> UpdateAsync(
        string storeCode,
        int registerId,
        int userId,
        UpdateRegisterRequestDto request,
        CancellationToken cancellationToken = default);
}