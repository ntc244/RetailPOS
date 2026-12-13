
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.Products.DTOs;
using RetailPOS.Application.Products.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/products")]
[Authorize(Policy = "StoreRead")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductQueryService _productQueryService;

    public ProductsController(
        IProductQueryService productQueryService)
    {
        _productQueryService = productQueryService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<StoreProductDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<StoreProductDto>>>
        GetByStoreCode(
            [FromRoute] string storeCode,
            CancellationToken cancellationToken)
    {
        var products = await _productQueryService
            .GetByStoreCodeAsync(
                storeCode,
                cancellationToken);

        if (products == null)
        {
            return NotFound(new
            {
                Message = $"Store '{storeCode}' was not found."
            });
        }

        return Ok(products);
    }

    [HttpGet("barcode/{barcode}")]
    [ProducesResponseType(
        typeof(StoreProductDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StoreProductDto>> GetByBarcode(
        [FromRoute] string storeCode,
        [FromRoute] string barcode,
        CancellationToken cancellationToken)
    {
        var product = await _productQueryService
            .GetByBarcodeAsync(
                storeCode,
                barcode,
                cancellationToken);

        if (product == null)
        {
            return NotFound(new
            {
                Message = "No sellable product found for this barcode.",
                StoreCode = storeCode,
                Barcode = barcode
            });
        }

        return Ok(product);
    }

    [HttpPost]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(
        typeof(CreateProductResponseDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateProductResponseDto>>
        CreateProduct(
            [FromRoute] string storeCode,
            [FromBody] CreateProductRequestDto request,
            [FromServices] IProductManagementService productService,
            CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiem tra cua hang trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // 2. Lay UserId tu JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 3. Goi Service tao san pham
        var result = await productService.CreateAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        // 4. Xu ly ket qua
        switch (result.Status)
        {
            case CreateProductStatus.Success:
                if (result.Product is null)
                {
                    throw new InvalidOperationException(
                        "Product result is missing.");
                }

                return StatusCode(
                    StatusCodes.Status201Created,
                    result.Product);

            case CreateProductStatus.InvalidRequest:
                return BadRequest(new
                {
                    message = result.Message
                        ?? "Invalid product information."
                });

            case CreateProductStatus.StoreNotFound:
                return NotFound(new
                {
                    message = "Store not found."
                });

            case CreateProductStatus.CategoryNotFound:
                return BadRequest(new
                {
                    message = "Category not found or inactive."
                });

            case CreateProductStatus.Forbidden:
                return Forbid();

            case CreateProductStatus.DuplicateSku:
                return Conflict(new
                {
                    message = "SKU already exists."
                });

            case CreateProductStatus.DuplicateBarcode:
                return Conflict(new
                {
                    message = "Barcode already exists."
                });

            case CreateProductStatus.Conflict:
                return Conflict(new
                {
                    message = result.Message
                        ?? "Product creation conflict."
                });

            default:
                throw new InvalidOperationException(
                    "Unexpected product creation result.");
        }
    }

    [HttpPut("{productId:int}")]
    [Authorize(Policy = "StoreManage")]
    public async Task<IActionResult> UpdateProduct(
        [FromRoute] string storeCode,
        [FromRoute] int productId,
        [FromBody] UpdateProductRequestDto request,
        [FromServices] IProductManagementService productService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // Kiem tra cua hang trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // Lay UserId tu JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        var result = await productService.UpdateProductAsync(
            storeCode,
            productId,
            userId,
            request,
            cancellationToken);

        return result.Status switch
        {
            UpdateProductStatus.Success =>
                NoContent(),

            UpdateProductStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = "Invalid product information."
                }),

            UpdateProductStatus.StoreNotFound =>
                NotFound(new
                {
                    message = "Store not found."
                }),

            UpdateProductStatus.ProductNotFound =>
                NotFound(new
                {
                    message = "Product not found."
                }),

            UpdateProductStatus.CategoryNotFound =>
                BadRequest(new
                {
                    message = "Category not found or inactive."
                }),

            UpdateProductStatus.Forbidden =>
                Forbid(),

            UpdateProductStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message ?? "Update conflict."
                }),

            _ => throw new InvalidOperationException(
                "Unexpected product update result.")
        };
    }

    [HttpPut("{productId:int}/price")]
    [Authorize(Policy = "StoreManage")]
    public async Task<IActionResult> UpdateProductPrice(
        [FromRoute] string storeCode,
        [FromRoute] int productId,
        [FromBody] UpdateProductPriceRequestDto request,
        [FromServices] IProductManagementService productService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // Kiem tra cua hang trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // Lay UserId tu JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        var result = await productService.UpdatePriceAsync(
            storeCode,
            productId,
            userId,
            request,
            cancellationToken);

        return result.Status switch
        {
            UpdateProductStatus.Success =>
                NoContent(),

            UpdateProductStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = "Invalid selling price."
                }),

            UpdateProductStatus.StoreNotFound =>
                NotFound(new
                {
                    message = "Store not found."
                }),

            UpdateProductStatus.ProductNotFound =>
                NotFound(new
                {
                    message = "Product not found."
                }),

            UpdateProductStatus.PriceNotFound =>
                NotFound(new
                {
                    message = "Store product price not found."
                }),

            UpdateProductStatus.Forbidden =>
                Forbid(),

            UpdateProductStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message ?? "Price update conflict."
                }),

            _ => throw new InvalidOperationException(
                "Unexpected price update result.")
        };
    }

    [HttpPost("{productId:int}/barcode/generate")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GenerateProductBarcode(
        [FromRoute] string storeCode,
        [FromRoute] int productId,
        [FromServices] IProductManagementService productService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        // 1. Kiem tra cua hang trong JWT
        string? tokenStore =
            User.FindFirst("store_code")?.Value;

        if (!string.Equals(
            tokenStore,
            storeCode,
            StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // 2. Lay UserId tu JWT
        if (!int.TryParse(
            User.FindFirst("sub")?.Value,
            out int userId))
        {
            return Forbid();
        }

        // 3. Goi Service cap ma vach noi bo
        var result = await productService.GenerateBarcodeAsync(
            storeCode,
            productId,
            userId,
            cancellationToken);

        // 4. Xu ly ket qua
        return result.Status switch
        {
            GenerateBarcodeStatus.Success =>
                StatusCode(
                    StatusCodes.Status201Created,
                    new
                    {
                        productId,
                        barcode = result.Barcode,
                        barcodeType = result.BarcodeType
                    }),

            GenerateBarcodeStatus.StoreNotFound =>
                NotFound(new
                {
                    message = "Store not found."
                }),

            GenerateBarcodeStatus.ProductNotFound =>
                NotFound(new
                {
                    message = "Product not found."
                }),

            GenerateBarcodeStatus.AlreadyHasBarcode =>
                Conflict(new
                {
                    message = result.Message
                        ?? "Product already has an active barcode."
                }),

            GenerateBarcodeStatus.Forbidden =>
                Forbid(),

            GenerateBarcodeStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                        ?? "Barcode generation conflict."
                }),

            _ => throw new InvalidOperationException(
                "Unexpected barcode generation result.")
        };
    }

}
