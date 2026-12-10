using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Extraction;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class DocumentExtractionService(
    IDocumentRepository documents,
    IProviderRepository providers,
    IContractService contracts,
    IExtractionQueue queue,
    IOptions<AiSettings> settings,
    TimeProvider time) : IDocumentExtractionService
{
    private const string DocumentNotFound = "Dokumentas nerastas.";
    private int MaxAttempts => settings.Value.MaxAttempts;

    public ExtractionCapabilitiesResponse GetCapabilities() =>
        new(settings.Value.IsEnabled, ExtractionSchemas.Supported.Order().ToList());

    public async Task<IReadOnlyList<DocumentExtractionSummary>> ListAsync(Guid householdId, CancellationToken ct = default) =>
        (await documents.GetExtractionsAsync(householdId, ct)).Select(DocumentExtractionSummary.From).ToList();

    public async Task<ServiceResult<DocumentExtractionResponse>> StartAsync(
        Guid householdId, Guid documentId, StartExtractionRequest request, CancellationToken ct = default)
    {
        var document = await documents.GetAsync(householdId, documentId, ct);
        if (document is null)
            return Fail(ServiceError.NotFound, DocumentNotFound);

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
            extraction = new DocumentExtraction { Id = Guid.CreateVersion7(), DocumentId = document.Id, Document = document };
            await documents.AddExtractionAsync(extraction, ct);
        }

        // Paleidžiant iš naujo ankstesnis rezultatas ir jo patikra pakeičiami.
        extraction.Category = category.Value;
        extraction.Status = ExtractionStatus.Pending;
        extraction.TextSource = null;
        extraction.ExtractedText = null;
        extraction.ResultJson = null;
        extraction.Error = null;
        extraction.ErrorCode = null;
        extraction.Confidence = null;
        extraction.UncertainFields = [];
        extraction.Model = null;
        extraction.InputTokens = null;
        extraction.OutputTokens = null;
        extraction.Attempts = 0;
        extraction.NextAttemptAt = null;
        extraction.LockedUntil = null;
        extraction.CompletedAt = null;
        ResetVerification(extraction);
        await documents.SaveChangesAsync(ct);

        queue.Notify();
        return Ok(extraction);
    }

    public async Task<DocumentExtractionResponse?> GetAsync(Guid householdId, Guid documentId, CancellationToken ct = default) =>
        await documents.GetAsync(householdId, documentId, ct) is { Extraction: { } e }
            ? DocumentExtractionResponse.From(e, MaxAttempts)
            : null;

    public async Task<ServiceResult<DocumentExtractionResponse>> CancelAsync(Guid householdId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetAsync(householdId, documentId, ct);
        if (document?.Extraction is not { } extraction)
            return Fail(ServiceError.NotFound, DocumentNotFound);
        if (extraction.Status != ExtractionStatus.Pending
            || await documents.CancelPendingExtractionAsync(extraction.Id, "Apdorojimas atšauktas.", ct) == 0)
            return Fail(ServiceError.Conflict, "Atšaukti galima tik laukiantį eilėje apdorojimą.");

        return await GetAsync(householdId, documentId, ct) is { } response
            ? ServiceResult<DocumentExtractionResponse>.Ok(response)
            : Fail(ServiceError.NotFound, DocumentNotFound);
    }

    public async Task<ServiceResult<DocumentExtractionResponse>> ReviewAsync(
        Guid householdId, Guid documentId, Guid userId, ReviewExtractionRequest request, CancellationToken ct = default)
    {
        var document = await documents.GetAsync(householdId, documentId, ct);
        if (document?.Extraction is not { } extraction)
            return Fail(ServiceError.NotFound, DocumentNotFound);
        if (extraction is not { Status: ExtractionStatus.Completed, ResultJson: { } aiResult })
            return Fail(ServiceError.Conflict, "Patikrinti galima tik sėkmingai ištrauktus duomenis.");

        var now = time.GetUtcNow();
        if (request.Action == ReviewAction.Reject)
        {
            if (request.ApplyToContract is { Count: > 0 })
                return Fail(ServiceError.Validation, "Atmestų duomenų negalima perkelti į sutartį.");
            ResetVerification(extraction);
            extraction.VerificationStatus = VerificationStatus.Rejected;
            extraction.VerifiedAt = now;
            extraction.VerifiedByUserId = userId;
            await documents.SaveChangesAsync(ct);
            return await Reloaded(householdId, documentId, ct);
        }

        if (request.Result is not { } submitted)
            return Fail(ServiceError.Validation, "Pateikite patvirtinamus duomenis.");
        var (verified, error) = ExtractionReview.Normalize(extraction.Category, submitted, aiResult);
        if (verified is null)
            return Fail(ServiceError.Validation, error!);

        var corrected = ExtractionReview.ChangedFields(extraction.Category, aiResult, verified);
        extraction.VerifiedResultJson = verified;
        extraction.CorrectedFields = corrected;
        extraction.VerificationStatus = corrected.Count == 0 ? VerificationStatus.Confirmed : VerificationStatus.Corrected;
        extraction.VerifiedAt = now;
        extraction.VerifiedByUserId = userId;

        if (request.ApplyToContract is { Count: > 0 } fields)
        {
            // Sutarties atnaujinimas išsaugo ir patikrą (tas pats DB kontekstas); klaidos atveju neišsaugoma niekas.
            var applied = await ApplyToContractAsync(document, extraction, verified, fields, ct);
            if (applied is not null)
                return Fail(applied.Value.Error, applied.Value.Message);
            extraction.AppliedToContractAt = now;
        }

        await documents.SaveChangesAsync(ct);
        return await Reloaded(householdId, documentId, ct);
    }

    /// <summary>Atnaujina susietą sutartį patvirtintomis reikšmėmis. Null – pavyko, kitaip klaida.</summary>
    private async Task<(ServiceError Error, string Message)?> ApplyToContractAsync(
        Document document, DocumentExtraction extraction, string verifiedJson, IReadOnlyCollection<ContractField> fields,
        CancellationToken ct)
    {
        if (document.Contract is not { } contract)
            return (ServiceError.Validation, "Dokumentas nesusietas su sutartimi.");
        if (contract.Category != extraction.Category)
            return (ServiceError.Validation, "Dokumento paslauga nesutampa su sutarties paslauga.");

        var data = JsonNode.Parse(verifiedJson);
        string? Text(string path) => ExtractionReview.Get(data, path)?.GetValue<string>();
        decimal? Number(string path) => ExtractionReview.Get(data, path)?.GetValue<decimal>();
        DateOnly? Date(string path) => Text(path) is { } d ? DateOnly.Parse(d, System.Globalization.CultureInfo.InvariantCulture) : null;

        foreach (var field in fields.Distinct())
        {
            if (ExtractionReview.Get(data, ContractFieldPaths[field]) is null)
                return (ServiceError.Validation, $"Dokumente nėra reikšmės laukui „{ContractFieldLabels[field]}“.");
        }

        var providerId = contract.ProviderId;
        var providerName = contract.ProviderName;
        if (fields.Contains(ContractField.ProviderName) && Text("provider.name") is { } name
            && !string.Equals(name, contract.ProviderName, StringComparison.OrdinalIgnoreCase))
        {
            // Jei teikėjas yra kataloge – susiejama su juo, kitaip lieka laisvu tekstu.
            var match = (await providers.GetActiveAsync(contract.Category, ct))
                .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            providerId = match?.Id;
            providerName = match?.Name ?? name;
        }

        T Pick<T>(ContractField field, T current, Func<T> value) => fields.Contains(field) ? value() : current;

        var request = new UpsertContractRequest(
            contract.Category,
            providerId,
            providerName,
            Pick(ContractField.PlanName, contract.PlanName, () => Text("planName")),
            Pick(ContractField.ContractNumber, contract.ContractNumber, () => Text("contractNumber")),
            Pick(ContractField.MonthlyCost, contract.MonthlyCost, () => Number("pricing.monthlyCost")!.Value),
            Pick(ContractField.StartDate, contract.StartDate, () => Date("contractTerms.startDate")),
            Pick(ContractField.EndDate, contract.EndDate, () => Date("contractTerms.endDate")),
            Pick(ContractField.DiscountEndDate, contract.DiscountEndDate, () => Date("pricing.discountEndDate")),
            Pick(ContractField.MonthlyCostAfterDiscount, contract.MonthlyCostAfterDiscount, () => Number("pricing.monthlyCostAfterDiscount")),
            Pick(ContractField.TerminationFee, contract.TerminationFee, () => Number("contractTerms.terminationFee")),
            Pick(ContractField.TerminationTerms, contract.TerminationTerms, () => Text("contractTerms.terminationTerms")),
            contract.Notes);

        if (request.MonthlyCost > 100_000 || request.MonthlyCostAfterDiscount > 100_000 || request.TerminationFee > 100_000)
            return (ServiceError.Validation, "Suma per didelė.");
        if (request.PlanName?.Length > 200 || request.ProviderName?.Length > 200 || request.ContractNumber?.Length > 100)
            return (ServiceError.Validation, "Tekstas per ilgas sutarties laukui.");

        var result = await contracts.UpdateAsync(document.HouseholdId, contract.Id, request, ct);
        return result.IsSuccess ? null : (result.Error, result.Message ?? "Nepavyko atnaujinti sutarties.");
    }

    /// <summary>Sutarties lauko šaltinis dokumento duomenyse.</summary>
    public static readonly IReadOnlyDictionary<ContractField, string> ContractFieldPaths = new Dictionary<ContractField, string>
    {
        [ContractField.ProviderName] = "provider.name",
        [ContractField.PlanName] = "planName",
        [ContractField.ContractNumber] = "contractNumber",
        [ContractField.MonthlyCost] = "pricing.monthlyCost",
        [ContractField.StartDate] = "contractTerms.startDate",
        [ContractField.EndDate] = "contractTerms.endDate",
        [ContractField.DiscountEndDate] = "pricing.discountEndDate",
        [ContractField.MonthlyCostAfterDiscount] = "pricing.monthlyCostAfterDiscount",
        [ContractField.TerminationFee] = "contractTerms.terminationFee",
        [ContractField.TerminationTerms] = "contractTerms.terminationTerms",
    };

    private static readonly Dictionary<ContractField, string> ContractFieldLabels = new()
    {
        [ContractField.ProviderName] = "Teikėjas",
        [ContractField.PlanName] = "Planas",
        [ContractField.ContractNumber] = "Sutarties nr.",
        [ContractField.MonthlyCost] = "Kaina per mėn.",
        [ContractField.StartDate] = "Pradžios data",
        [ContractField.EndDate] = "Pabaigos data",
        [ContractField.DiscountEndDate] = "Nuolaida galioja iki",
        [ContractField.MonthlyCostAfterDiscount] = "Kaina pasibaigus nuolaidai",
        [ContractField.TerminationFee] = "Nutraukimo mokestis",
        [ContractField.TerminationTerms] = "Nutraukimo sąlygos",
    };

    private static void ResetVerification(DocumentExtraction e)
    {
        e.VerificationStatus = VerificationStatus.Unverified;
        e.VerifiedResultJson = null;
        e.CorrectedFields = [];
        e.VerifiedAt = null;
        e.VerifiedByUserId = null;
        e.VerifiedByUser = null;
        e.AppliedToContractAt = null;
    }

    private async Task<ServiceResult<DocumentExtractionResponse>> Reloaded(Guid householdId, Guid documentId, CancellationToken ct) =>
        await GetAsync(householdId, documentId, ct) is { } response
            ? ServiceResult<DocumentExtractionResponse>.Ok(response)
            : Fail(ServiceError.NotFound, DocumentNotFound);

    private ServiceResult<DocumentExtractionResponse> Ok(DocumentExtraction e) =>
        ServiceResult<DocumentExtractionResponse>.Ok(DocumentExtractionResponse.From(e, MaxAttempts));

    private static ServiceResult<DocumentExtractionResponse> Fail(ServiceError error, string message) =>
        ServiceResult<DocumentExtractionResponse>.Fail(error, message);
}
