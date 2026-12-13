
using RetailPOS.Application.Authentication.DTOs;

namespace RetailPOS.Application.Authentication.Interfaces;

public interface IEmployeeAuthenticationService
{
    Task<AuthenticatedEmployeeDto?> ValidateCredentialsAsync(
        string userName,
        string password,
        string storeCode,
        CancellationToken cancellationToken = default);
}
