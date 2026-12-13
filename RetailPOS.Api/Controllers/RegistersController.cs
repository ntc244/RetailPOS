
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.Registers.DTOs;
using RetailPOS.Application.Registers.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/registers")]
[Authorize(Policy = "StoreRead")]
public sealed class RegistersController : ControllerBase
{
    private readonly IRegisterQueryService _registerQueryService;
    private readonly IRegisterManagementService _registerManagementService;

    public RegistersController(
        IRegisterQueryService registerQueryService,
        IRegisterManagementService registerManagementService)
    {
        _registerQueryService = registerQueryService;
        _registerManagementService = registerManagementService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<RegisterStatusDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RegisterStatusDto>>>
        GetByStoreCode(
            [FromRoute] string storeCode,
            CancellationToken cancellationToken)
    {
        var registers = await _registerQueryService
            .GetByStoreCodeAsync(
                storeCode,
                cancellationToken);

        if (registers == null)
        {
            return NotFound(new
            {
                Message = $"Store '{storeCode}' was not found."
            });
        }

        return Ok(registers);
    }

    [HttpPost]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(RegisterDetailDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromRoute] string storeCode,
        [FromBody] CreateRegisterRequestDto request,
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

        var result = await _registerManagementService.CreateAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return CreatedAtAction(
                nameof(GetByStoreCode),
                new { storeCode },
                result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid register request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "Register code already exists." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to create register." })
        };
    }

    [HttpPut("{registerId:int}")]
    [Authorize(Policy = "StoreManage")]
    [ProducesResponseType(typeof(RegisterDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        [FromRoute] string storeCode,
        [FromRoute] int registerId,
        [FromBody] UpdateRegisterRequestDto request,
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

        var result = await _registerManagementService.UpdateAsync(
            storeCode,
            registerId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid register update request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Register not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to update register." })
        };
    }
}

