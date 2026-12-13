
using Microsoft.EntityFrameworkCore;
using RetailPOS.Application.Products.DTOs;
using RetailPOS.Application.Products.Interfaces;
using RetailPOS.Infrastructure.Persistence;

namespace RetailPOS.Infrastructure.Services;

public sealed class CategoryQueryService
    : ICategoryQueryService
{
    private readonly RetailPosDbContext _db;

    public CategoryQueryService(RetailPosDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<CategoryLookupDto>?>
        GetActiveByStoreAsync(
            string storeCode,
            CancellationToken cancellationToken = default)
    {
        // 1. Kiem tra cua hang
        bool storeExists = await _db.Stores
            .AsNoTracking()
            .AnyAsync(
                x => x.StoreCode == storeCode && x.IsActive,
                cancellationToken);

        if (!storeExists)
        {
            return null;
        }

        // 2. Lay tat ca danh muc dang hoat dong
        // Categories la danh muc dung chung he thong
        var categories = await _db.Categories
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.CategoryName)
            .ThenBy(x => x.CategoryId)
            .Select(x => new CategoryLookupDto
            {
                CategoryId = x.CategoryId,
                CategoryCode = x.CategoryCode,
                CategoryName = x.CategoryName
            })
            .ToListAsync(cancellationToken);

        return categories;
    }
}
