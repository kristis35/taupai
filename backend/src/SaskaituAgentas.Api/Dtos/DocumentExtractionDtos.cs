using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Duomenų ištraukimo paleidimas.</summary>
public class StartExtractionRequest
{
    /// <summary>
    /// Paslaugos rūšis (<c>Electricity</c>, <c>Mobile</c>, <c>Internet</c>). Neprivaloma, jei dokumentas susietas su
    /// sutartimi – tada imama sutarties kategorija.
    /// </summary>
    public ContractCategory? Category { get; set; }
}

/// <summary>
/// Ištraukimo būsena ir rezultatas. <c>result</c> – AI rezultatas JSON pagal kategorijos schemą (bendri laukai:
/// <c>provider</c>, <c>planName</c>, <c>pricing</c>, <c>contractTerms</c>, <c>billingPeriod</c>; paslaugos:
/// <c>plan</c>, <c>usage</c>; vertinimas: <c>confidence</c>, <c>uncertainFields</c>). Reikšmės, kurių dokumente nėra, –
/// <c>null</c>. <c>verifiedResult</c> – vartotojo patvirtinti / pataisyti duomenys (ta pati schema).
/// </summary>
public record DocumentExtractionResponse(
    Guid DocumentId,
    Guid? ContractId,
    ContractCategory Category,
    ExtractionStatus Status,
    ExtractionTextSource? TextSource,
    JsonElement? Result,
    /// <summary>Paskutinė klaida. Kai <c>status</c> – <c>Pending</c>, bus bandoma dar kartą (<c>nextAttemptAt</c>).</summary>
    string? Error,
    ExtractionErrorCode? ErrorCode,
    int Attempts,
    int MaxAttempts,
    DateTimeOffset? NextAttemptAt,
    ExtractionConfidence? Confidence,
    IReadOnlyList<string> UncertainFields,
    /// <summary>AI duomenys ištraukti, bet vartotojas jų dar nepatikrino.</summary>
    bool NeedsReview,
    VerificationStatus VerificationStatus,
    JsonElement? VerifiedResult,
    IReadOnlyList<string> CorrectedFields,
    DateTimeOffset? VerifiedAt,
    string? VerifiedBy,
    DateTimeOffset? AppliedToContractAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt)
{
    public static DocumentExtractionResponse From(DocumentExtraction e, int maxAttempts) => new(
        e.DocumentId,
        e.Document?.ContractId,
        e.Category,
        e.Status,
        e.TextSource,
        Parse(e.ResultJson),
        e.Error,
        e.ErrorCode,
        e.Attempts,
        maxAttempts,
        e.Status == ExtractionStatus.Pending ? e.NextAttemptAt : null,
        e.Confidence,
        e.UncertainFields,
        NeedsReviewFor(e),
        e.VerificationStatus,
        Parse(e.VerifiedResultJson),
        e.CorrectedFields,
        e.VerifiedAt,
        e.VerifiedByUser?.FullName,
        e.AppliedToContractAt,
        e.CreatedAt,
        e.UpdatedAt,
        e.CompletedAt);

    public static bool NeedsReviewFor(DocumentExtraction e) =>
        e.Status == ExtractionStatus.Completed && e.VerificationStatus == VerificationStatus.Unverified;

    private static JsonElement? Parse(string? json) => json is null ? null : JsonDocument.Parse(json).RootElement.Clone();
}

/// <summary>Namų ūkio dokumentų apdorojimo užduočių sąrašo eilutė.</summary>
public record DocumentExtractionSummary(
    Guid DocumentId,
    string FileName,
    DocumentType DocumentType,
    Guid? ContractId,
    string? ContractProviderName,
    ContractCategory Category,
    ExtractionStatus Status,
    string? Error,
    ExtractionErrorCode? ErrorCode,
    int Attempts,
    DateTimeOffset? NextAttemptAt,
    ExtractionConfidence? Confidence,
    int UncertainFieldCount,
    bool NeedsReview,
    VerificationStatus VerificationStatus,
    DateTimeOffset UpdatedAt)
{
    public static DocumentExtractionSummary From(DocumentExtraction e) => new(
        e.DocumentId,
        e.Document!.FileName,
        e.Document.Type,
        e.Document.ContractId,
        e.Document.Contract?.ProviderName,
        e.Category,
        e.Status,
        e.Error,
        e.ErrorCode,
        e.Attempts,
        e.Status == ExtractionStatus.Pending ? e.NextAttemptAt : null,
        e.Confidence,
        e.UncertainFields.Count,
        DocumentExtractionResponse.NeedsReviewFor(e),
        e.VerificationStatus,
        e.UpdatedAt);
}

public enum ReviewAction
{
    /// <summary>Patvirtinti duomenis (su pataisymais, jei <c>result</c> skiriasi nuo AI rezultato).</summary>
    Confirm,
    /// <summary>Pažymėti, kad AI duomenys netinkami (pvz. ne tas dokumentas).</summary>
    Reject,
}

/// <summary>Sutarties laukai, kuriuos galima atnaujinti iš patvirtintų dokumento duomenų.</summary>
public enum ContractField
{
    ProviderName,
    PlanName,
    ContractNumber,
    MonthlyCost,
    StartDate,
    EndDate,
    DiscountEndDate,
    MonthlyCostAfterDiscount,
    TerminationFee,
    TerminationTerms,
}

/// <summary>AI ištrauktų duomenų patikra: patvirtinimas (su pataisymais) arba atmetimas.</summary>
public class ReviewExtractionRequest
{
    [Required] public ReviewAction? Action { get; set; }

    /// <summary>
    /// <c>Confirm</c> atveju – visi duomenys pagal kategorijos schemą (be <c>confidence</c> ir <c>uncertainFields</c>).
    /// Laukai, kurių vartotojas nepakeitė, – kaip AI rezultate.
    /// </summary>
    public JsonElement? Result { get; set; }

    /// <summary>
    /// Neprivaloma (<c>Confirm</c>): susietos sutarties laukai, kuriuos atnaujinti patvirtintomis reikšmėmis.
    /// Tušti (null) dokumento laukai sutarties neperrašo.
    /// </summary>
    public List<ContractField>? ApplyToContract { get; set; }
}

/// <summary>AI ištraukimo galimybės frontend'ui.</summary>
public record ExtractionCapabilitiesResponse(bool Enabled, IReadOnlyList<ContractCategory> Categories);
