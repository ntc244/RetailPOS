
namespace RetailPOS.Application.Authentication.DTOs;

public sealed class AuthenticatedEmployeeDto
{
    public int UserId { get; init; }

    public string UserName { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string StoreCode { get; init; } = string.Empty;

    public IReadOnlyList<string> RoleCodes { get; init; }
        = Array.Empty<string>();
}
