using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class ProviderService(IProviderRepository providers) : IProviderService
{
    public async Task<IReadOnlyList<ProviderResponse>> GetActiveAsync(ContractCategory? category, CancellationToken ct = default) =>
        (await providers.GetActiveAsync(category, ct)).Select(ProviderResponse.From).ToList();
}
