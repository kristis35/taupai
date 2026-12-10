using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Vieno ištraukimo apdorojimas: failas iš saugyklos → teksto ištraukimas (PDF teksto sluoksnis) arba failas
/// tiesiogiai (skenuotas PDF, nuotrauka) → AI pagal kategorijos schemą → rezultatas DB.
/// </summary>
public class ExtractionProcessor(
    AppDbContext db,
    IDocumentStorage storage,
    IDocumentTextExtractor textExtractor,
    IDocumentAiExtractor aiExtractor,
    IOptions<AiSettings> settings,
    TimeProvider time,
    ILogger<ExtractionProcessor> logger)
{
    private const int MaxAttempts = 3;
    private readonly AiSettings _settings = settings.Value;

    public async Task ProcessAsync(Guid extractionId, CancellationToken ct)
    {
        var extraction = await db.DocumentExtractions
            .Include(e => e.Document)
            .FirstOrDefaultAsync(e => e.Id == extractionId, ct);
        if (extraction?.Document is not { } document) return; // ištrinta
        if (extraction.Status is not (ExtractionStatus.Pending or ExtractionStatus.Processing)) return;

        // Pvz. API vis nukrinta apdorojant tą patį failą – nebandome be galo.
        if (extraction.Attempts >= MaxAttempts)
        {
            extraction.Status = ExtractionStatus.Failed;
            extraction.Error = "Nepavyko apdoroti dokumento.";
            extraction.CompletedAt = time.GetUtcNow();
            await TrySaveAsync(ct);
            return;
        }

        extraction.Status = ExtractionStatus.Processing;
        extraction.Attempts++;
        if (!await TrySaveAsync(ct)) return;

        try
        {
            await using var stream = await storage.OpenReadAsync(document.StorageKey, ct)
                ?? throw new AiExtractionException("Dokumento failas nerastas.");
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct);
            var bytes = buffer.ToArray();

            var input = BuildInput(extraction, document, bytes);
            var output = await aiExtractor.ExtractAsync(input, ct);

            extraction.Status = ExtractionStatus.Completed;
            extraction.ResultJson = output.ResultJson;
            extraction.Model = output.Model;
            extraction.InputTokens = output.InputTokens;
            extraction.OutputTokens = output.OutputTokens;
            extraction.Error = null;
            logger.LogInformation(
                "Dokumento {DocumentId} duomenys ištraukti ({Source}, {InputTokens}+{OutputTokens} žetonų)",
                document.Id, extraction.TextSource, output.InputTokens, output.OutputTokens);
        }
        catch (AiExtractionException e)
        {
            extraction.Status = ExtractionStatus.Failed;
            extraction.Error = e.Message;
            logger.LogWarning(e.InnerException, "Dokumento {DocumentId} ištraukimas nepavyko: {Error}", document.Id, e.Message);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            extraction.Status = ExtractionStatus.Failed;
            extraction.Error = "Nepavyko apdoroti dokumento.";
            logger.LogError(e, "Dokumento {DocumentId} ištraukimo klaida", document.Id);
        }

        extraction.CompletedAt = time.GetUtcNow();
        await TrySaveAsync(CancellationToken.None);
    }

    private AiExtractionInput BuildInput(DocumentExtraction extraction, Document document, byte[] bytes)
    {
        // PDF su teksto sluoksniu – siunčiamas tik tekstas (pigiau, greičiau, tekstas išsaugomas patikrai).
        var text = textExtractor.ExtractText(bytes, document.ContentType);
        if (text is not null
            && PdfPigTextExtractor.MeaningfulLength(text) >= _settings.MinPdfTextChars
            && text.Length <= _settings.MaxPdfTextChars)
        {
            extraction.TextSource = ExtractionTextSource.PdfText;
            extraction.ExtractedText = text;
            return new AiExtractionInput(extraction.Category, text, null, document.ContentType, document.FileName);
        }

        // Skenuotas PDF ar nuotrauka – AI skaito patį failą (atpažįsta tekstą).
        if (bytes.LongLength > _settings.MaxFileBytesForAi)
            throw new AiExtractionException("Failas per didelis automatiniam apdorojimui.");
        extraction.TextSource = ExtractionTextSource.File;
        extraction.ExtractedText = null;
        return new AiExtractionInput(extraction.Category, null, bytes, document.ContentType, document.FileName);
    }

    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false; // dokumentas ištrintas apdorojimo metu
        }
    }
}
