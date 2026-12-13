
namespace RetailPOS.Application.Registers.DTOs;

public sealed class RegisterStatusDto
{
    public int RegisterId { get; init; }

    public string RegisterCode { get; init; } = string.Empty;

    public string RegisterName { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public bool HasOpenShift { get; init; }
}
