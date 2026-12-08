using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record ProviderResponse(Guid Id, string Name, IReadOnlyList<ContractCategory> Categories, string? Website)
{
    public static ProviderResponse From(Provider p) => new(p.Id, p.Name, p.Categories, p.Website);
}
