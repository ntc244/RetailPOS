namespace RetailPOS.Application.Registers.DTOs;

public sealed class CreateRegisterRequestDto
{
    public string RegisterCode { get; init; } = string.Empty;

    public string RegisterName { get; init; } = string.Empty;
}

public sealed class UpdateRegisterRequestDto
{
    public string RegisterName { get; init; } = string.Empty;

    public bool IsActive { get; init; } = true;
}

public sealed class RegisterDetailDto
{
    public int RegisterId { get; init; }

    public string StoreCode { get; init; } = string.Empty;

    public string RegisterCode { get; init; } = string.Empty;

    public string RegisterName { get; init; } = string.Empty;

    public bool IsActive { get; init; }

    public bool HasOpenShift { get; init; }
}