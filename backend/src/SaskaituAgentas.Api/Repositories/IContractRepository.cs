using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public record ContractWithDocumentCount(Contract Contract, int DocumentCount);

public interface IContractRepository
{
    /// <summary>Namų ūkio sutartys; <paramref name="search"/> ieško teikėjo, plano ir sutarties numerio.</summary>
    Task<IReadOnlyList<ContractWithDocumentCount>> GetByHouseholdAsync(
        Guid householdId, ContractCategory? category = null, string? search = null, CancellationToken ct = default);

    /// <summary>Sutartis (sekama pakeitimams).</summary>
    Task<Contract?> GetByIdAsync(Guid householdId, Guid contractId, CancellationToken ct = default);

    /// <summary>Sutartis su teikėju ir dokumentais – detaliai peržiūrai.</summary>
    Task<Contract?> GetDetailAsync(Guid householdId, Guid contractId, CancellationToken ct = default);

    Task<int> CountDocumentsAsync(Guid contractId, CancellationToken ct = default);
    Task AddAsync(Contract contract, CancellationToken ct = default);
    void Remove(Contract contract);
    Task SaveChangesAsync(CancellationToken ct = default);
}
