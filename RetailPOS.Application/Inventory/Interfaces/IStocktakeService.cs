using RetailPOS.Application.Inventory.DTOs;

namespace RetailPOS.Application.Inventory.Interfaces;

public interface IStocktakeService
{
    Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> CreateAsync(
        string storeCode,
        int userId,
        CreateStocktakeRequestDto? request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> RecordCountsAsync(
        string storeCode,
        int stocktakeId,
        int userId,
        RecordStocktakeCountsRequestDto request,
        CancellationToken cancellationToken = default);

    Task<(bool Ok, string ErrorCode, string? Message, StocktakeResponseDto? Data)> ApproveAsync(
        string storeCode,
        int stocktakeId,
        int performedByUserId,
        ApproveStocktakeRequestDto? request,
        CancellationToken cancellationToken = default);
}