using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Services;

public interface IProviderService
{
    Task<IReadOnlyList<ProviderResponse>> GetActiveAsync(ContractCategory? category, CancellationToken ct = default);
}
