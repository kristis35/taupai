using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public interface IDocumentRepository
{
    /// <summary>Namų ūkio dokumentai (naujausi pirmi); su <paramref name="contractId"/> – tik tos sutarties.</summary>
    Task<IReadOnlyList<Document>> GetByHouseholdAsync(Guid householdId, Guid? contractId = null, CancellationToken ct = default);

    /// <summary>Namų ūkio dokumentas su sutartimi ir ištraukimu (sekamas pakeitimams).</summary>
    Task<Document?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default);

    /// <summary>Dokumentas nepriklausomai nuo namų ūkio – tik administravimui.</summary>
    Task<Document?> GetByIdAsync(Guid documentId, CancellationToken ct = default);

    Task<bool> ContractExistsAsync(Guid householdId, Guid contractId, CancellationToken ct = default);
    /// <summary>Namų ūkio dokumentų ištraukimai su dokumentu ir sutartimi (naujausiai atnaujinti pirmi).</summary>
    Task<IReadOnlyList<DocumentExtraction>> GetExtractionsAsync(Guid householdId, CancellationToken ct = default);

    /// <summary>
    /// Atšaukia laukiančią užduotį (atominiu UPDATE – jei darbuotojas ją jau paėmė, nieko nekeičia). Grąžina pakeistų
    /// įrašų skaičių.
    /// </summary>
    Task<int> CancelPendingExtractionAsync(Guid extractionId, string error, CancellationToken ct = default);

    Task AddExtractionAsync(DocumentExtraction extraction, CancellationToken ct = default);
    Task AddAsync(Document document, CancellationToken ct = default);
    void Remove(Document document);
    Task SaveChangesAsync(CancellationToken ct = default);
}
