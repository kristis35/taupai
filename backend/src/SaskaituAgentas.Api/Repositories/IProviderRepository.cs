using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public interface IProviderRepository
{
    /// <summary>Aktyvūs teikėjai pagal pavadinimą; <paramref name="category"/> – tik tą paslaugą teikiantys.</summary>
    Task<IReadOnlyList<Provider>> GetActiveAsync(ContractCategory? category, CancellationToken ct = default);
    Task<Provider?> GetByIdAsync(Guid id, CancellationToken ct = default);
}
