using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RetailPOS.Application.AuditLogs.DTOs;
using RetailPOS.Application.AuditLogs.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/stores/{storeCode}/audit-logs")]
[Authorize(Policy = "StoreRead")]
public sealed class AuditLogsController : ControllerBase
{
    private readonly IAuditLogQueryService _auditLogQueryService;

    public AuditLogsController(IAuditLogQueryService auditLogQueryService)
    {
        _auditLogQueryService = auditLogQueryService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(AuditLogPagedResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStoreAuditLogs(
        [FromRoute] string storeCode,
        [FromQuery] string? actionCode,
        [FromQuery] string? entityType,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        Response.Headers.CacheControl = "no-store";

        string? tokenStore = User.FindFirst("store_code")?.Value;
        if (!string.Equals(tokenStore, storeCode, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!int.TryParse(User.FindFirst("sub")?.Value, out int actingUserId))
        {
            return Forbid();
        }

        var result = await _auditLogQueryService.GetStoreAuditLogsAsync(
            storeCode,
            actingUserId,
            new AuditLogQueryRequestDto
            {
                ActionCode = actionCode,
                EntityType = entityType,
                From = from,
                To = to,
                Page = page,
                PageSize = pageSize
            },
            cancellationToken);

        if (result.Ok && result.Data is not null)
        {
            return Ok(result.Data);
        }

        return result.ErrorCode switch
        {
            "BAD_REQUEST" => BadRequest(new { message = result.Message ?? "Invalid audit log query." }),
            "FORBIDDEN" => Forbid(),
            "NOT_FOUND" => NotFound(new { message = result.Message ?? "Store not found." }),
            _ => BadRequest(new { message = result.Message ?? "Failed to retrieve audit logs." })
        };
    }
}