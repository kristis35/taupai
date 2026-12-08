using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

public interface IDocumentService
{
    Task<IReadOnlyList<DocumentResponse>> GetByHouseholdAsync(Guid householdId, Guid? contractId = null, CancellationToken ct = default);
    Task<DocumentResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default);

    Task<ServiceResult<DocumentResponse>> UploadAsync(
        Guid householdId, Guid uploadedByUserId, UploadDocumentRequest request, CancellationToken ct = default);

    /// <summary>
    /// Atidaro dokumento turinį. <paramref name="householdId"/> – savininko namų ūkis; <c>null</c> – administratorius
    /// (prieiga prie bet kurio dokumento). Grąžina null, jei dokumento nėra ar jis priklauso kitam namų ūkiui.
    /// </summary>
    Task<DocumentContent?> OpenAsync(Guid? householdId, Guid documentId, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid householdId, Guid documentId, CancellationToken ct = default);
}
