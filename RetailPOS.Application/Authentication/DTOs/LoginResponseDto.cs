
namespace RetailPOS.Application.Authentication.DTOs;

public sealed class LoginResponseDto
{
    public string AccessToken { get; init; } = string.Empty;

    public string TokenType { get; init; } = "Bearer";

    public DateTimeOffset ExpiresAtUtc { get; init; }

    public AuthenticatedEmployeeDto Employee { get; init; }
        = new();
}
