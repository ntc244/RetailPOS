namespace RetailPOS.Application.Users.DTOs;

public sealed class StoreUserDto
{
    public int UserId { get; init; }

    public string UserName { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public string StoreCode { get; init; } = string.Empty;

    public string RoleCode { get; init; } = string.Empty;

    public string RoleName { get; init; } = string.Empty;

    public DateTimeOffset AssignedAt { get; init; }
}

public sealed class CreateStoreUserRequestDto
{
    public string UserName { get; init; } = string.Empty;

    public string DisplayName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string Password { get; init; } = string.Empty;

    public string RoleCode { get; init; } = "CASHIER";
}

public sealed class UpdateStoreUserRequestDto
{
    public string DisplayName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string RoleCode { get; init; } = "CASHIER";

    public bool IsActive { get; init; } = true;
}