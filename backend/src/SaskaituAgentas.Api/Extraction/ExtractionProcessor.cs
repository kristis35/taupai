using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Dokumentų apdorojimo užduotys: užduoties rezervavimas iš DB eilės ir vykdymas – failas iš saugyklos → teksto
/// ištraukimas (PDF teksto sluoksnis) arba failas tiesiogiai (skenuotas PDF, nuotrauka) → AI pagal kategorijos
/// schemą → rezultatas ir patikimumas DB.
/// <para>
/// Klaidos: laikinos (AI perkrauta, tinklas, netinkamas atsakymas) kartojamos su didėjančia pauze
/// (<see cref="AiSettings.RetryDelay"/>) iki <see cref="AiSettings.MaxAttempts"/> bandymų; kitos (AI atsisakė,
/// failas netinkamas) užduotį baigia iš karto. Vartotojui rodomas pranešimas be vidinių detalių.
/// </para>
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
    private readonly AiSettings _settings = settings.Value;

    /// <summary>
    /// Rezervuoja kitą vykdytiną užduotį: laukiančią (kurios pakartojimo laikas atėjo) arba apdorojamą, kurios
    /// rezervacija pasibaigė (API kopija nukrito). <c>FOR UPDATE SKIP LOCKED</c> – kelios kopijos tos pačios
    /// užduoties nepaims. Null – vykdytinų užduočių nėra.
    /// </summary>
    public async Task<Guid?> ClaimNextAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var lockedUntil = now + _settings.JobLease;
        var ids = await db.Database.SqlQuery<Guid>($"""
            UPDATE document_extractions
            SET status = 'Processing', attempts = attempts + 1, locked_until = {lockedUntil}, updated_at = {now}
            WHERE id = (
                SELECT id FROM document_extractions
                WHERE (status = 'Pending' AND (next_attempt_at IS NULL OR next_attempt_at <= {now}))
                   OR (status = 'Processing' AND (locked_until IS NULL OR locked_until < {now}))
                ORDER BY next_attempt_at NULLS FIRST, updated_at
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        return ids.Count > 0 ? ids[0] : null;
    }

    /// <summary>Vykdo rezervuotą užduotį (<see cref="ClaimNextAsync"/>).</summary>
    public async Task ProcessAsync(Guid extractionId, CancellationToken ct)
    {
        var extraction = await db.DocumentExtractions
            .Include(e => e.Document)
            .FirstOrDefaultAsync(e => e.Id == extractionId, ct);
        if (extraction?.Document is not { } document) return; // ištrinta
        if (extraction.Status != ExtractionStatus.Processing) return;

        // Pvz. API kopija vis nukrinta apdorojant tą patį failą – nebandome be galo.
        if (extraction.Attempts > _settings.MaxAttempts)
        {
            Fail(extraction, new AiExtractionException("Nepavyko apdoroti dokumento.", ExtractionErrorCode.Unexpected));
            await TrySaveAsync(CancellationToken.None);
            return;
        }

        try
        {
            await using var stream = await storage.OpenReadAsync(document.StorageKey, ct)
                ?? throw new AiExtractionException("Dokumento failas nerastas.", ExtractionErrorCode.FileMissing);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, ct);
            var bytes = buffer.ToArray();

            var input = BuildInput(extraction, document, bytes);
            var output = await aiExtractor.ExtractAsync(input, ct);

            extraction.Status = ExtractionStatus.Completed;
            extraction.ResultJson = output.ResultJson;
            (extraction.Confidence, extraction.UncertainFields) = ExtractionReview.ReadConfidence(extraction.Category, output.ResultJson);
            extraction.Model = output.Model;
            extraction.InputTokens = output.InputTokens;
            extraction.OutputTokens = output.OutputTokens;
            extraction.Error = null;
            extraction.ErrorCode = null;
            extraction.NextAttemptAt = null;
            extraction.LockedUntil = null;
            extraction.CompletedAt = time.GetUtcNow();
            logger.LogInformation(
                "Dokumento {DocumentId} duomenys ištraukti ({Source}, {InputTokens}+{OutputTokens} žetonų, patikimumas {Confidence})",
                document.Id, extraction.TextSource, output.InputTokens, output.OutputTokens, extraction.Confidence);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // API stabdoma – užduotis grąžinama į eilę, bandymas neskaičiuojamas.
            extraction.Status = ExtractionStatus.Pending;
            extraction.Attempts = Math.Max(0, extraction.Attempts - 1);
            extraction.LockedUntil = null;
            await TrySaveAsync(CancellationToken.None);
            throw;
        }
        catch (AiExtractionException e)
        {
            Fail(extraction, e);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Dokumento {DocumentId} apdorojimo klaida", document.Id);
            Fail(extraction, AnthropicDocumentAiExtractor.Classify(e)
                ?? new AiExtractionException("Nepavyko apdoroti dokumento.", ExtractionErrorCode.Unexpected, e));
        }

        await TrySaveAsync(CancellationToken.None);
    }

    /// <summary>Laikina klaida – kartojama vėliau (jei liko bandymų), kita – užduotis baigiama klaida.</summary>
    private void Fail(DocumentExtraction extraction, AiExtractionException error)
    {
        var retry = error.IsTransient && extraction.Attempts < _settings.MaxAttempts;
        extraction.Error = retry || !error.IsTransient
            ? error.Message
            : "Nepavyko apdoroti dokumento po kelių bandymų. Bandykite vėliau.";
        extraction.ErrorCode = error.Code;
        extraction.LockedUntil = null;
        if (retry)
        {
            var delay = _settings.RetryDelay(extraction.Attempts);
            extraction.Status = ExtractionStatus.Pending;
            extraction.NextAttemptAt = time.GetUtcNow() + delay;
            logger.LogWarning(error.InnerException,
                "Dokumento {DocumentId} apdorojimas nepavyko ({Code}, bandymas {Attempt}/{Max}), kartosime po {Delay}",
                extraction.DocumentId, error.Code, extraction.Attempts, _settings.MaxAttempts, delay);
        }
        else
        {
            extraction.Status = ExtractionStatus.Failed;
            extraction.NextAttemptAt = null;
            extraction.CompletedAt = time.GetUtcNow();
            logger.LogWarning(error.InnerException,
                "Dokumento {DocumentId} apdorojimas nepavyko ({Code}, bandymas {Attempt}): {Error}",
                extraction.DocumentId, error.Code, extraction.Attempts, error.Message);
        }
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
            throw new AiExtractionException("Failas per didelis automatiniam apdorojimui.", ExtractionErrorCode.TooLarge);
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
