
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.Sales.DTOs;
using RetailPOS.Application.Sales.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route(
    "api/stores/{storeCode}/registers/{registerCode}/shifts/{cashierShiftId:long}/sales")]
[Authorize(Policy = "StoreRead")]
public sealed class SalesController : ControllerBase
{
    private readonly ISaleService _saleService;

    public SalesController(ISaleService saleService)
    {
        _saleService = saleService;
    }

    [HttpPost]
    [ProducesResponseType(
        typeof(CreateSaleResponseDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateSaleResponseDto>>
        CreateSale(
            [FromRoute] string storeCode,
            [FromRoute] string registerCode,
            [FromRoute] long cashierShiftId,
            [FromBody] CreateSaleRequestDto request,
            CancellationToken cancellationToken)
    {
        // 1. Không cache phản hồi thanh toán
        Response.Headers.CacheControl = "no-store";

        // 2. Lấy UserId từ JWT đã xác thực
        var userIdText = User.FindFirst("sub")?.Value;

        if (!int.TryParse(userIdText, out var userId))
        {
            return Forbid();
        }

        // 3. Gọi SaleService xử lý giao dịch
        var result = await _saleService.CreateAsync(
            storeCode,
            registerCode,
            cashierShiftId,
            userId,
            request,
            cancellationToken);

        // 4. Chuyển kết quả thành HTTP Response
        return result.Status switch
        {
            CreateSaleStatus.Success
                when result.Sale is not null
                => Ok(result.Sale),

            CreateSaleStatus.InvalidRequest
                => BadRequest(new
                {
                    Message = result.Message
                        ?? "Invalid checkout request."
                }),

            CreateSaleStatus.StoreNotFound
                => NotFound(new
                {
                    Message = "Store was not found."
                }),

            CreateSaleStatus.RegisterNotFound
                => NotFound(new
                {
                    Message = "Register was not found."
                }),

            CreateSaleStatus.Forbidden
                => Forbid(),

            CreateSaleStatus.ShiftNotOpen
                => Conflict(new
                {
                    Message = "Cashier shift is not OPEN."
                }),

            CreateSaleStatus.ProductNotSellable
                => Conflict(new
                {
                    Message = result.Message
                        ?? "Product is not available for sale."
                }),

            CreateSaleStatus.InsufficientStock
                => Conflict(new
                {
                    Message = result.Message
                        ?? "Insufficient inventory."
                }),

            CreateSaleStatus.Conflict
                => Conflict(new
                {
                    Message = result.Message
                        ?? "Checkout conflict."
                }),

            _ => throw new InvalidOperationException(
                           "Unexpected sale result.")
        };
    }

    [HttpPost("/api/stores/{storeCode}/sales/{saleId:int}/void")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(VoidSaleResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<VoidSaleResponseDto>> VoidSale(
        [FromRoute] string storeCode,
        [FromRoute] int saleId,
        [FromBody] VoidSaleRequestDto? request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var userIdText = User.FindFirst("sub")?.Value;
        if (!int.TryParse(userIdText, out var userId))
        {
            return Forbid();
        }

        var result = await _saleService.VoidSaleAsync(
            storeCode,
            saleId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { Message = result.Message ?? "Invalid void request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { Message = result.Message ?? "Resource not found." }),
            "CONFLICT" => Conflict(new { Message = result.Message ?? "Cannot void sale." }),
            _ => BadRequest(new { Message = result.Message ?? "Failed to void sale." })
        };
    }

    [HttpPost("/api/stores/{storeCode}/sales/{saleId:int}/refund")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(RefundSaleResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RefundSaleResponseDto>> RefundSale(
        [FromRoute] string storeCode,
        [FromRoute] int saleId,
        [FromBody] RefundSaleRequestDto request,
        CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        var userIdText = User.FindFirst("sub")?.Value;
        if (!int.TryParse(userIdText, out var userId))
        {
            return Forbid();
        }

        var result = await _saleService.RefundSaleAsync(
            storeCode,
            saleId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { Message = result.Message ?? "Invalid refund request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { Message = result.Message ?? "Resource not found." }),
            "CONFLICT" => Conflict(new { Message = result.Message ?? "Cannot refund sale." }),
            _ => BadRequest(new { Message = result.Message ?? "Failed to refund sale." })
        };
    }
}
