
using System.ComponentModel.DataAnnotations;

namespace RetailPOS.Application.Authentication.DTOs;

public sealed class LoginRequestDto
{
    [Required]
    public string UserName { get; init; } = string.Empty;

    [Required]
    public string Password { get; init; } = string.Empty;

    [Required]
    public string StoreCode { get; init; } = string.Empty;
}
