using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Extraction;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class DocumentExtractionService(
    IDocumentRepository documents,
    IExtractionQueue queue,
    IOptions<AiSettings> settings) : IDocumentExtractionService
{
    public ExtractionCapabilitiesResponse GetCapabilities() =>
        new(settings.Value.IsEnabled, ExtractionSchemas.Supported.Order().ToList());

    public async Task<ServiceResult<DocumentExtractionResponse>> StartAsync(
        Guid householdId, Guid documentId, StartExtractionRequest request, CancellationToken ct = default)
    {
        var document = await documents.GetAsync(householdId, documentId, ct);
        if (document is null)
            return Fail(ServiceError.NotFound, "Dokumentas nerastas.");

        if (!settings.Value.IsEnabled)
            return Fail(ServiceError.Unavailable, "AI duomenų ištraukimas šiuo metu išjungtas.");

        var category = request.Category ?? document.Contract?.Category;
        if (category is null)
            return Fail(ServiceError.Validation, "Nurodykite paslaugos rūšį (elektra, mobilusis ryšys ar internetas).");
        if (!ExtractionSchemas.IsSupported(category.Value))
            return Fail(ServiceError.Validation, "Duomenis ištraukti galima tik iš elektros, mobiliojo ryšio ir interneto dokumentų.");

        var extraction = document.Extraction;
        if (extraction is { Status: ExtractionStatus.Pending or ExtractionStatus.Processing })
            return Fail(ServiceError.Conflict, "Dokumentas jau apdorojamas.");

        if (extraction is null)
        {
            extraction = new DocumentExtraction { Id = Guid.CreateVersion7(), DocumentId = document.Id };
            await documents.AddExtractionAsync(extraction, ct);
        }

        // Paleidžiant iš naujo ankstesnis rezultatas pakeičiamas.
        extraction.Category = category.Value;
        extraction.Status = ExtractionStatus.Pending;
        extraction.TextSource = null;
        extraction.ExtractedText = null;
        extraction.ResultJson = null;
        extraction.Error = null;
        extraction.Model = null;
        extraction.InputTokens = null;
        extraction.OutputTokens = null;
        extraction.Attempts = 0;
        extraction.CompletedAt = null;
        await documents.SaveChangesAsync(ct);

        queue.Enqueue(extraction.Id);
        return ServiceResult<DocumentExtractionResponse>.Ok(DocumentExtractionResponse.From(extraction));
    }

    public async Task<DocumentExtractionResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default) =>
        await documents.GetAsync(householdId, documentId, ct) is { Extraction: { } e } ? DocumentExtractionResponse.From(e) : null;

    private static ServiceResult<DocumentExtractionResponse> Fail(ServiceError error, string message) =>
        ServiceResult<DocumentExtractionResponse>.Fail(error, message);
}
