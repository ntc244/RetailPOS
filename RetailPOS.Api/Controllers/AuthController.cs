
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RetailPOS.Api.Services;
using RetailPOS.Application.AuditLogs.Interfaces;
using RetailPOS.Application.Authentication.DTOs;
using RetailPOS.Application.Authentication.Interfaces;

namespace RetailPOS.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly IEmployeeAuthenticationService _authService;
    private readonly JwtTokenService _jwtTokenService;
    private readonly ITokenRevocationService _tokenRevocationService;
    private readonly IAuditLogWriter _auditLogWriter;

    public AuthController(
        IEmployeeAuthenticationService authService,
        JwtTokenService jwtTokenService,
        ITokenRevocationService tokenRevocationService,
        IAuditLogWriter auditLogWriter)
    {
        _authService = authService;
        _jwtTokenService = jwtTokenService;
        _tokenRevocationService = tokenRevocationService;
        _auditLogWriter = auditLogWriter;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [ProducesResponseType(
        typeof(LoginResponseDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponseDto>> Login(
        [FromBody] LoginRequestDto request,
        CancellationToken cancellationToken)
    {
        // Không cho cache phản hồi đăng nhập
        Response.Headers.CacheControl = "no-store";

        // 1. Xác thực nhân viên và quyền cửa hàng
        var employee = await _authService
            .ValidateCredentialsAsync(
                request.UserName,
                request.Password,
                request.StoreCode,
                cancellationToken);

        if (employee == null)
        {
            return Unauthorized(new
            {
                Message = "Invalid username, password or store access."
            });
        }

        // 2. Tạo JWT sau khi xác thực thành công
        var tokenResult = _jwtTokenService.GenerateToken(
            employee);

        // 3. Trả JWT và thông tin nhân viên
        var response = new LoginResponseDto
        {
            AccessToken = tokenResult.AccessToken,
            TokenType = "Bearer",
            ExpiresAtUtc = tokenResult.ExpiresAtUtc,
            Employee = employee
        };

        return Ok(response);
    }
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetCurrentUser()
    {
        Response.Headers.CacheControl = "no-store";

        return Ok(new
        {
            UserId = User.FindFirst("sub")?.Value,

            UserName = User.Identity?.Name,

            StoreCode = User.FindFirst("store_code")?.Value,

            RoleCodes = User.FindAll("role")
                .Select(claim => claim.Value)
                .ToArray()
        });
    }

    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        string? jti = User.FindFirst("jti")?.Value;
        string? expRaw = User.FindFirst("exp")?.Value;

        var expiresAt = long.TryParse(expRaw, out long expUnix)
            ? DateTimeOffset.FromUnixTimeSeconds(expUnix)
            : DateTimeOffset.UtcNow.AddHours(8);

        if (!string.IsNullOrWhiteSpace(jti))
        {
            _tokenRevocationService.Revoke(jti, expiresAt);
        }

        int? userId = int.TryParse(User.FindFirst("sub")?.Value, out int parsedUserId)
            ? parsedUserId
            : null;

        await _auditLogWriter.WriteAsync(
            storeId: null,
            actorUserId: userId,
            actionCode: "AUTH_LOGOUT",
            entityType: "UserSession",
            entityId: jti ?? (userId?.ToString() ?? "unknown"),
            outcome: "SUCCESS",
            details: new { StoreCode = User.FindFirst("store_code")?.Value },
            cancellationToken: cancellationToken);

        return NoContent();
    }

}
