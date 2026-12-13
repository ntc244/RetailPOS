using RetailPOS.Application.Users.DTOs;

namespace RetailPOS.Application.Users.Interfaces;

public interface IUserManagementService
{
    Task<(bool Ok, string ErrorCode, string? Message, IReadOnlyList<StoreUserDto>? Data)> GetStoreUsersAsync(
        string storeCode,
        int actingUserId,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, StoreUserDto? Data)> CreateStoreUserAsync(
        string storeCode,
        int actingUserId,
        CreateStoreUserRequestDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, StoreUserDto? Data)> UpdateStoreUserAsync(
        string storeCode,
        int targetUserId,
        int actingUserId,
        UpdateStoreUserRequestDto request,
        CancellationToken cancellationToken = default);
}