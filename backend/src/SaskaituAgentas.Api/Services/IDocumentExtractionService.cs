using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

public interface IDocumentExtractionService
{
    ExtractionCapabilitiesResponse GetCapabilities();

    /// <summary>Namų ūkio dokumentų apdorojimo užduotys ir jų patikros būsena (naujausiai atnaujintos pirmos).</summary>
    Task<IReadOnlyList<DocumentExtractionSummary>> ListAsync(Guid householdId, CancellationToken ct = default);

    /// <summary>Paleidžia (arba paleidžia iš naujo) dokumento duomenų ištraukimą; apdorojama fone.</summary>
    Task<ServiceResult<DocumentExtractionResponse>> StartAsync(
        Guid householdId, Guid documentId, StartExtractionRequest request, CancellationToken ct = default);

    /// <summary>Ištraukimo būsena ir rezultatas. Null – dokumento nėra arba ištraukimas nepaleistas.</summary>
    Task<DocumentExtractionResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default);

    /// <summary>Atšaukia eilėje laukiančią (dar neapdorojamą) užduotį.</summary>
    Task<ServiceResult<DocumentExtractionResponse>> CancelAsync(Guid householdId, Guid documentId, CancellationToken ct = default);

    /// <summary>Vartotojo patikra: patvirtina (su pataisymais) arba atmeta AI duomenis; pasirinktinai atnaujina sutartį.</summary>
    Task<ServiceResult<DocumentExtractionResponse>> ReviewAsync(
        Guid householdId, Guid documentId, Guid userId, ReviewExtractionRequest request, CancellationToken ct = default);
}
