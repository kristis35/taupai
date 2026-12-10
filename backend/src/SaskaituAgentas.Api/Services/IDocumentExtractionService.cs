using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

public interface IDocumentExtractionService
{
    ExtractionCapabilitiesResponse GetCapabilities();

    /// <summary>Paleidžia (arba paleidžia iš naujo) dokumento duomenų ištraukimą; apdorojama fone.</summary>
    Task<ServiceResult<DocumentExtractionResponse>> StartAsync(
        Guid householdId, Guid documentId, StartExtractionRequest request, CancellationToken ct = default);

    /// <summary>Ištraukimo būsena ir rezultatas. Null – dokumento nėra arba ištraukimas nepaleistas.</summary>
    Task<DocumentExtractionResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default);
}
