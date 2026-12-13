
using Microsoft.AspNetCore.Authorization;

namespace RetailPOS.Api.Authorization;

public sealed class StoreRoleRequirement
    : IAuthorizationRequirement
{
    public string[] AllowedRoles { get; }

    public StoreRoleRequirement(params string[] allowedRoles)
    {
        AllowedRoles = allowedRoles;
    }
}
