
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using RetailPOS.Application.Products.DTOs;
using RetailPOS.Application.Products.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/categories")]
[Authorize(Policy = "StoreRead")]
public sealed class CategoriesController : ControllerBase
{
    private readonly ICategoryQueryService _categoryService;

    public CategoriesController(
        ICategoryQueryService categoryService)
    {
        _categoryService = categoryService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<CategoryLookupDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCategories(
        [FromRoute] string storeCode,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // Kiem tra cua hang duoc chon trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        var categories =
            await _categoryService.GetActiveByStoreAsync(
                storeCode,
                cancellationToken);

        if (categories is null)
        {
            return NotFound(new
            {
                message = "Store not found or inactive."
            });
        }

        return Ok(categories);
    }
}
