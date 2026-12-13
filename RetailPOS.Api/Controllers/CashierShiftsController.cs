
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.CashierShifts.DTOs;
using RetailPOS.Application.CashierShifts.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/registers/{registerCode}/shifts")]
[Authorize(Policy = "StoreRead")]
public sealed class CashierShiftsController : ControllerBase
{
    private readonly ICashierShiftService _shiftService;

    public CashierShiftsController(
        ICashierShiftService shiftService)
    {
        _shiftService = shiftService;
    }

    [HttpPost("open")]
    [ProducesResponseType(
        typeof(OpenCashierShiftResponseDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<OpenCashierShiftResponseDto>>
        OpenShift(
            [FromRoute] string storeCode,
            [FromRoute] string registerCode,
            [FromBody] OpenCashierShiftRequestDto request,
            CancellationToken cancellationToken)
    {
        // 1. Lấy UserId từ JWT đã xác thực
        var userIdText = User.FindFirst("sub")?.Value;

        if (!int.TryParse(userIdText, out var userId))
        {
            return Forbid();
        }

        // 2. Kiểm tra tiền mặt đầu ca
        if (request.OpeningCashAmount is not decimal amount)
        {
            return BadRequest(new
            {
                Message = "Opening cash amount is required."
            });
        }

        // 3. Gọi nghiệp vụ mở ca
        var result = await _shiftService.OpenAsync(
            storeCode,
            registerCode,
            userId,
            amount,
            cancellationToken);

        // 4. Chuyển kết quả nghiệp vụ thành HTTP Response
        switch (result.Status)
        {
            case OpenCashierShiftStatus.Success
                when result.Shift is not null:

                return StatusCode(
                    StatusCodes.Status201Created,
                    result.Shift);

            case OpenCashierShiftStatus.InvalidAmount:

                return BadRequest(new
                {
                    Message = "Invalid opening cash amount."
                });

            case OpenCashierShiftStatus.StoreNotFound:

                return NotFound(new
                {
                    Message = "Store was not found."
                });

            case OpenCashierShiftStatus.RegisterNotFound:

                return NotFound(new
                {
                    Message = "Register was not found."
                });

            case OpenCashierShiftStatus.Forbidden:

                return Forbid();

            case OpenCashierShiftStatus.AlreadyOpen:

                return Conflict(new
                {
                    Message = "This register already has an open shift."
                });

            default:
                throw new InvalidOperationException(
                    "Unexpected cashier shift result.");
        }
    }


    [HttpPost("{cashierShiftId:long}/close")]
    [ProducesResponseType(
        typeof(CloseCashierShiftResponseDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CloseCashierShiftResponseDto>>
        CloseShift(
            [FromRoute] string storeCode,
            [FromRoute] string registerCode,
            [FromRoute] long cashierShiftId,
            [FromBody] CloseCashierShiftRequestDto request,
            CancellationToken cancellationToken)
    {
        // 1. Lấy nhân viên từ JWT
        var userIdText = User.FindFirst("sub")?.Value;

        if (!int.TryParse(userIdText, out var userId))
        {
            return Forbid();
        }

        // 2. Kiểm tra số tiền kiểm đếm
        if (request.CountedCashAmount is not decimal amount)
        {
            return BadRequest(new
            {
                Message = "Counted cash amount is required."
            });
        }

        // 3. Gọi Service đóng ca
        var result = await _shiftService.CloseAsync(
            storeCode,
            registerCode,
            cashierShiftId,
            userId,
            amount,
            cancellationToken);

        // 4. Chuyển kết quả nghiệp vụ thành HTTP Response
        switch (result.Status)
        {
            case CloseCashierShiftStatus.Success
                when result.Shift is not null:

                return Ok(result.Shift);

            case CloseCashierShiftStatus.InvalidAmount:

                return BadRequest(new
                {
                    Message = "Invalid counted cash amount."
                });

            case CloseCashierShiftStatus.StoreNotFound:

                return NotFound(new
                {
                    Message = "Store was not found."
                });

            case CloseCashierShiftStatus.RegisterNotFound:

                return NotFound(new
                {
                    Message = "Register was not found."
                });

            case CloseCashierShiftStatus.ShiftNotFound:

                return NotFound(new
                {
                    Message = "Cashier shift was not found."
                });

            case CloseCashierShiftStatus.Forbidden:

                return Forbid();

            case CloseCashierShiftStatus.ShiftNotOpen:

                return Conflict(new
                {
                    Message = "Cashier shift is not OPEN."
                });


            case CloseCashierShiftStatus.SalesPresent:

                return Conflict(new
                {
                    Message = "Shift contains sales with unsupported " +
                              "or incomplete payment records."
                });


            case CloseCashierShiftStatus.ConcurrencyConflict:

                return Conflict(new
                {
                    Message = "Cashier shift was changed by " +
                              "another request. Please reload."
                });

            default:

                throw new InvalidOperationException(
                    "Unexpected cashier shift result.");
        }
    }

}
