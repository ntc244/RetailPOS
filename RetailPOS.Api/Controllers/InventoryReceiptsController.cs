
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.Inventory.DTOs;
using RetailPOS.Application.Inventory.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
public sealed class InventoryReceiptsController : ControllerBase
{

    [HttpPost("/api/stores/{storeCode}/inventory/receipts")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(
        typeof(ReceiptStockResponseDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReceiveStock(
        [FromRoute] string storeCode,
        [FromBody] ReceiptStockRequestDto request,
        [FromServices] IInventoryReceiptService receiptService,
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

        // 3. Goi Service nhap kho da xay dung
        var result = await receiptService.ReceiveAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        // 4. Xu ly ket qua
        return result.Status switch
        {
            ReceiptStockStatus.Created
                when result.Receipt is not null =>
                StatusCode(
                    StatusCodes.Status201Created,
                    result.Receipt),

            ReceiptStockStatus.AlreadyProcessed =>
                Ok(new
                {
                    alreadyProcessed = true,
                    stockMovementId = result.ExistingMovementId,
                    movementRequestId =
                        request.MovementRequestId.Trim(),
                    message = "Receipt already processed."
                }),

            ReceiptStockStatus.InvalidRequest =>
                BadRequest(new
                {
                    message = result.Message
                        ?? "Invalid inventory receipt."
                }),

            ReceiptStockStatus.StoreNotFound =>
                NotFound(new
                {
                    message = "Store not found."
                }),

            ReceiptStockStatus.ProductNotAvailable =>
                NotFound(new
                {
                    message = "Product is not available at this store."
                }),

            ReceiptStockStatus.Forbidden =>
                Forbid(),

            ReceiptStockStatus.Conflict =>
                Conflict(new
                {
                    message = result.Message
                        ?? "Inventory receipt conflict."
                }),

            _ => throw new InvalidOperationException(
                           "Unexpected inventory receipt result.")
        };
    }

    [HttpGet("/api/stores/{storeCode}/inventory/movements")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(
        typeof(StockMovementHistoryResponseDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStockMovements(
        [FromRoute] string storeCode,
        [FromQuery] StockMovementHistoryQueryDto query,
        [FromServices] IStockMovementHistoryService historyService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await historyService.GetHistoryAsync(
            storeCode,
            userId,
            query,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid movement history request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to get stock movements." })
        };
    }

    [HttpPost("/api/stores/{storeCode}/inventory/stocktakes")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(StocktakeResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateStocktake(
        [FromRoute] string storeCode,
        [FromBody] CreateStocktakeRequestDto? request,
        [FromServices] IStocktakeService stocktakeService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await stocktakeService.CreateAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return StatusCode(StatusCodes.Status201Created, result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid stocktake request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to create stocktake." })
        };
    }

    [HttpPut("/api/stores/{storeCode}/inventory/stocktakes/{stocktakeId:int}/counts")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(StocktakeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RecordStocktakeCounts(
        [FromRoute] string storeCode,
        [FromRoute] int stocktakeId,
        [FromBody] RecordStocktakeCountsRequestDto request,
        [FromServices] IStocktakeService stocktakeService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await stocktakeService.RecordCountsAsync(
            storeCode,
            stocktakeId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid count request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Stocktake not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "Stocktake count conflict." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to record stocktake counts." })
        };
    }

    [HttpPost("/api/stores/{storeCode}/inventory/stocktakes/{stocktakeId:int}/approve")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(StocktakeResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ApproveStocktake(
        [FromRoute] string storeCode,
        [FromRoute] int stocktakeId,
        [FromBody] ApproveStocktakeRequestDto? request,
        [FromServices] IStocktakeService stocktakeService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await stocktakeService.ApproveAsync(
            storeCode,
            stocktakeId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid approval request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Stocktake not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "Stocktake approval conflict." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to approve stocktake." })
        };
    }

    [HttpPost("/api/stores/{storeCode}/inventory/adjustments")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(AdjustInventoryResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AdjustInventory(
        [FromRoute] string storeCode,
        [FromBody] AdjustInventoryRequestDto request,
        [FromServices] IInventoryAdjustmentService adjustmentService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await adjustmentService.AdjustAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        return result.Status switch
        {
            InventoryAdjustmentStatus.Created when result.Adjustment is not null =>
                StatusCode(StatusCodes.Status201Created, result.Adjustment),

            InventoryAdjustmentStatus.AlreadyProcessed =>
                Ok(new
                {
                    alreadyProcessed = true,
                    stockMovementId = result.ExistingMovementId,
                    adjustmentRequestId = request.AdjustmentRequestId.Trim(),
                    message = "Adjustment already processed."
                }),

            InventoryAdjustmentStatus.InvalidRequest =>
                BadRequest(new { message = result.Message ?? "Invalid inventory adjustment." }),

            InventoryAdjustmentStatus.InsufficientStock =>
                BadRequest(new { message = result.Message ?? "Insufficient stock for adjustment." }),

            InventoryAdjustmentStatus.StoreNotFound or
            InventoryAdjustmentStatus.ProductNotAvailable =>
                NotFound(new { message = result.Message ?? "Store or product not found." }),

            InventoryAdjustmentStatus.Forbidden =>
                Forbid(),

            InventoryAdjustmentStatus.Conflict =>
                Conflict(new { message = result.Message ?? "Inventory adjustment conflict." }),

            _ => throw new InvalidOperationException("Unexpected inventory adjustment result.")
        };
    }

    [HttpGet("/api/stores/{storeCode}/suppliers")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(IReadOnlyList<SupplierResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSuppliers(
        [FromRoute] string storeCode,
        [FromQuery] bool? isActive,
        [FromQuery] string? search,
        [FromServices] ISupplierService supplierService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await supplierService.GetListAsync(
            storeCode,
            userId,
            isActive,
            search,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid supplier query." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to get suppliers." })
        };
    }

    [HttpPost("/api/stores/{storeCode}/suppliers")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(SupplierResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateSupplier(
        [FromRoute] string storeCode,
        [FromBody] CreateSupplierRequestDto request,
        [FromServices] ISupplierService supplierService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await supplierService.CreateAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return StatusCode(StatusCodes.Status201Created, result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid supplier data." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "Supplier already exists." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to create supplier." })
        };
    }

    [HttpPut("/api/stores/{storeCode}/suppliers/{supplierId:int}")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(SupplierResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateSupplier(
        [FromRoute] string storeCode,
        [FromRoute] int supplierId,
        [FromBody] UpdateSupplierRequestDto request,
        [FromServices] ISupplierService supplierService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await supplierService.UpdateAsync(
            storeCode,
            supplierId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid supplier data." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Supplier or store not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "Supplier update conflict." }),

            _ => BadRequest(new { message = result.Message ?? "Failed to update supplier." })
        };
    }

    [HttpGet("/api/stores/{storeCode}/inventory/alerts")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(InventoryAlertsResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetInventoryAlerts(
        [FromRoute] string storeCode,
        [FromQuery] decimal? threshold,
        [FromQuery] string? status,
        [FromServices] IInventoryAlertService inventoryAlertService,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int userId))
        {
            return Forbid();
        }

        var result = await inventoryAlertService.GetAlertsAsync(
            storeCode,
            userId,
            threshold,
            status,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid inventory alert query." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to get inventory alerts." })
        };
    }

}
