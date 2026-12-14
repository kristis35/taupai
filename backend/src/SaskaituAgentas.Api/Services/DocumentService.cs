using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Services;

public class DocumentService(
    IDocumentRepository documents,
    IDocumentStorage storage,
    IVirusScanner scanner,
    IOptions<DocumentSettings> settings,
    ILogger<DocumentService> logger) : IDocumentService
{
    private const int MaxFileNameLength = 200;
    private static readonly HashSet<string> KnownExtensions = [".pdf", ".jpg", ".jpeg", ".png"];

    public async Task<IReadOnlyList<DocumentResponse>> GetByHouseholdAsync(Guid householdId, Guid? contractId = null, CancellationToken ct = default) =>
        (await documents.GetByHouseholdAsync(householdId, contractId, ct)).Select(DocumentResponse.From).ToList();

    public async Task<DocumentResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default) =>
        await documents.GetAsync(householdId, documentId, ct) is { } d ? DocumentResponse.From(d) : null;

    public async Task<ServiceResult<DocumentResponse>> UploadAsync(
        Guid householdId, Guid uploadedByUserId, UploadDocumentRequest request, CancellationToken ct = default)
    {
        var file = request.File!; // [Required] – patikrinta modelio validacijos
        var maxBytes = settings.Value.MaxFileSizeBytes;

        if (file.Length == 0)
            return Fail("Failas tuščias.");
        if (file.Length > maxBytes)
            return Fail($"Failas per didelis. Didžiausias leidžiamas dydis – {FormatMegabytes(maxBytes)} MB.");

        // Tipas – pagal turinį; kliento Content-Type ir plėtiniu nepasitikime.
        string? contentType;
        await using (var head = file.OpenReadStream())
        {
            var header = new byte[FileSignature.HeaderLength];
            var read = await head.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
            contentType = FileSignature.Detect(header.AsSpan(0, read));
        }
        if (contentType is null)
            return Fail("Leidžiami tik PDF, JPG ir PNG failai.");

        if (request.ContractId is { } contractId && !await documents.ContractExistsAsync(householdId, contractId, ct))
            return ServiceResult<DocumentResponse>.Fail(ServiceError.NotFound, "Sutartis nerasta.");

        // Turinio patikra (ar tikrai toks failas, be vykdomojo turinio) ir antivirusinis tikrinimas – prieš įrašant.
        byte[] bytes;
        await using (var all = file.OpenReadStream())
        {
            using var buffer = new MemoryStream((int)file.Length);
            await all.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }
        if (ContentInspector.Inspect(bytes, contentType) is { } problem)
        {
            logger.LogWarning("Atmestas įkeliamas failas ({ContentType}, {Size} B): {Problem}", contentType, bytes.Length, problem);
            return Fail(problem);
        }

        var scan = await scanner.ScanAsync(new MemoryStream(bytes, writable: false), ct);
        switch (scan.Verdict)
        {
            case ScanVerdict.Infected:
                logger.LogWarning("Antivirusinė programa atmetė failą: {Signature}, namų ūkis {HouseholdId}, vartotojas {UserId}",
                    scan.Signature, householdId, uploadedByUserId);
                return Fail("Faile aptikta kenkėjiška programa – jis neįkeltas.");
            case ScanVerdict.Unavailable:
                logger.LogError("Failo patikrinti nepavyko: {Error}", scan.Error);
                return ServiceResult<DocumentResponse>.Fail(ServiceError.Unavailable,
                    "Failo patikrinti šiuo metu nepavyko. Bandykite po kelių minučių.");
        }

        var id = Guid.CreateVersion7();
        var document = new Document
        {
            Id = id,
            HouseholdId = householdId,
            ContractId = request.ContractId,
            UploadedByUserId = uploadedByUserId,
            Type = request.Type!.Value,
            FileName = CleanFileName(file.FileName, contentType),
            ContentType = contentType,
            SizeBytes = file.Length,
            StorageKey = $"{householdId:N}/{id:N}",
        };

        await using (var content = new MemoryStream(bytes, writable: false))
            await storage.SaveAsync(document.StorageKey, content, ct);

        try
        {
            await documents.AddAsync(document, ct);
            await documents.SaveChangesAsync(ct);
        }
        catch
        {
            // Neįrašius metaduomenų failas niekam nepriklausytų – pašaliname.
            await storage.DeleteAsync(document.StorageKey, CancellationToken.None);
            throw;
        }

        return ServiceResult<DocumentResponse>.Ok(DocumentResponse.From(document));
    }

    public async Task<DocumentContent?> OpenAsync(Guid? householdId, Guid documentId, CancellationToken ct = default)
    {
        var document = householdId is { } hid
            ? await documents.GetAsync(hid, documentId, ct)
            : await documents.GetByIdAsync(documentId, ct);
        if (document is null) return null;

        var stream = await storage.OpenReadAsync(document.StorageKey, ct);
        if (stream is null)
        {
            logger.LogError("Dokumento {DocumentId} failo {StorageKey} saugykloje nėra", document.Id, document.StorageKey);
            return null;
        }
        return new DocumentContent(document, stream);
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetAsync(householdId, documentId, ct);
        if (document is null) return false;

        documents.Remove(document);
        await documents.SaveChangesAsync(ct);
        try
        {
            await storage.DeleteAsync(document.StorageKey, CancellationToken.None);
        }
        catch (Exception e)
        {
            // Įrašas jau ištrintas – failas nebepasiekiamas per API; paliekame jį žurnale sutvarkymui.
            logger.LogWarning(e, "Nepavyko ištrinti dokumento failo {StorageKey}", document.StorageKey);
        }
        return true;
    }

    /// <summary>
    /// Rodomas failo pavadinimas: be kelio ir valdymo simbolių, ne ilgesnis nei <see cref="MaxFileNameLength"/>,
    /// su plėtiniu, atitinkančiu tikrąjį turinio tipą.
    /// </summary>
    internal static string CleanFileName(string? fileName, string contentType)
    {
        var name = fileName ?? "";
        name = name[(name.LastIndexOfAny(['/', '\\']) + 1)..];
        name = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim().Trim('.');

        var expected = FileSignature.ExtensionFor(contentType);
        var ext = Path.GetExtension(name).ToLowerInvariant();
        var extensionMatches = ext == expected || (contentType == FileSignature.Jpeg && ext == ".jpeg");
        // Neatitinkantis žinomas plėtinys (pvz. PNG pavadintas „.pdf“) pakeičiamas, kitas – paliekamas pavadinime.
        var stem = extensionMatches || KnownExtensions.Contains(ext) ? name[..^ext.Length] : name;
        if (string.IsNullOrWhiteSpace(stem)) stem = "dokumentas";

        var suffix = extensionMatches ? name[^ext.Length..] : expected;
        if (stem.Length + suffix.Length > MaxFileNameLength)
            stem = stem[..(MaxFileNameLength - suffix.Length)];
        return stem + suffix;
    }

    private static string FormatMegabytes(long bytes) =>
        (bytes / (1024.0 * 1024.0)).ToString("0.#", System.Globalization.CultureInfo.GetCultureInfo("lt-LT"));

    private static ServiceResult<DocumentResponse> Fail(string message) =>
        ServiceResult<DocumentResponse>.Fail(ServiceError.Validation, message);
}
