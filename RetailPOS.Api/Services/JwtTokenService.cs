
using System.Security.Claims;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using RetailPOS.Application.Authentication.DTOs;

namespace RetailPOS.Api.Services;

public sealed record JwtTokenResult(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc);

public sealed class JwtTokenService
{
    private readonly string _issuer;
    private readonly string _audience;
    private readonly SigningCredentials _signingCredentials;

    private readonly IHostEnvironment _environment;


    public JwtTokenService(IConfiguration configuration, IHostEnvironment environment)
    {
        _issuer = configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException(
                "Missing JWT Issuer.");

        _audience = configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException(
                "Missing JWT Audience.");

        var signingKey = configuration["Jwt:SigningKey"]
            ?? throw new InvalidOperationException(
                "Missing JWT SigningKey.");

        byte[] keyBytes;

        try
        {
            keyBytes = Convert.FromBase64String(signingKey);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "JWT SigningKey must be Base64 encoded.");
        }

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT SigningKey must contain at least 32 bytes.");
        }

        _signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);
        _environment = environment;
    }

    public JwtTokenResult GenerateToken(
        AuthenticatedEmployeeDto employee)
    {
        var now = DateTimeOffset.UtcNow;
        // Development: 8 giờ | Production: 30 phút
        var tokenLifetimeMinutes =
            _environment.IsDevelopment() ? 480 : 30;

        var expiresAt = now.AddMinutes(tokenLifetimeMinutes);

        // Thông tin xác định nhân viên và cửa hàng
        var claims = new List<Claim>
        {
            new Claim("sub", employee.UserId.ToString()),

            new Claim(
                "preferred_username",
                employee.UserName),

            new Claim(
                "store_code",
                employee.StoreCode),

            new Claim(
                "jti",
                Guid.NewGuid().ToString("N"))
        };

        // Thêm các vai trò đã được xác minh
        foreach (var role in employee.RoleCodes)
        {
            claims.Add(new Claim("role", role));
        }

        // Thông tin ký và thời hạn JWT
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),

            Issuer = _issuer,
            Audience = _audience,

            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,

            SigningCredentials = _signingCredentials
        };

        // Tạo JWT dưới dạng chuỗi
        var tokenHandler = new JsonWebTokenHandler();

        var token = tokenHandler.CreateToken(descriptor);

        return new JwtTokenResult(
            token,
            expiresAt);
    }
}
