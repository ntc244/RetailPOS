
using RetailPOS.Application.Registers.DTOs;

namespace RetailPOS.Application.Registers.Interfaces;

public interface IRegisterQueryService
{
    Task<IReadOnlyList<RegisterStatusDto>?>
        GetByStoreCodeAsync(
            string storeCode,
            CancellationToken cancellationToken = default);
}
