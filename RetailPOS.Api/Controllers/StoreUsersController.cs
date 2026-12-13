using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.Users.DTOs;
using RetailPOS.Application.Users.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/users")]
[Authorize(Policy = "StoreManage")]
public sealed class StoreUsersController : ControllerBase
{
    private readonly IUserManagementService _userManagementService;

    public StoreUsersController(IUserManagementService userManagementService)
    {
        _userManagementService = userManagementService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<StoreUserDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUsers(
        [FromRoute] string storeCode,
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

        var result = await _userManagementService.GetStoreUsersAsync(
            storeCode,
            userId,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to get store users." })
        };
    }

    [HttpPost]
    [ProducesResponseType(typeof(StoreUserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateUser(
        [FromRoute] string storeCode,
        [FromBody] CreateStoreUserRequestDto request,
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

        var result = await _userManagementService.CreateStoreUserAsync(
            storeCode,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return CreatedAtAction(
                nameof(GetUsers),
                new { storeCode },
                result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid user request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store or role not found." }),
            "CONFLICT" => Conflict(new { message = result.Message ?? "User already exists." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to create store user." })
        };
    }

    [HttpPut("{targetUserId:int}")]
    [ProducesResponseType(typeof(StoreUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUser(
        [FromRoute] string storeCode,
        [FromRoute] int targetUserId,
        [FromBody] UpdateStoreUserRequestDto request,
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

        var result = await _userManagementService.UpdateStoreUserAsync(
            storeCode,
            targetUserId,
            userId,
            request,
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid user update request." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "User assignment not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to update store user." })
        };
    }
}