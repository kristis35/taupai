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
/// Ištraukimo būsena ir rezultatas. <c>result</c> – JSON pagal kategorijos schemą (bendri laukai: <c>provider</c>,
/// <c>planName</c>, <c>pricing</c>, <c>contractTerms</c>, <c>billingPeriod</c>; paslaugos: <c>plan</c>, <c>usage</c>).
/// Reikšmės, kurių dokumente nėra, – <c>null</c>.
/// </summary>
public record DocumentExtractionResponse(
    Guid DocumentId,
    ContractCategory Category,
    ExtractionStatus Status,
    ExtractionTextSource? TextSource,
    JsonElement? Result,
    string? Error,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? CompletedAt)
{
    public static DocumentExtractionResponse From(DocumentExtraction e) => new(
        e.DocumentId,
        e.Category,
        e.Status,
        e.TextSource,
        e.ResultJson is null ? null : JsonDocument.Parse(e.ResultJson).RootElement.Clone(),
        e.Error,
        e.CreatedAt,
        e.UpdatedAt,
        e.CompletedAt);
}

/// <summary>AI ištraukimo galimybės frontend'ui.</summary>
public record ExtractionCapabilitiesResponse(bool Enabled, IReadOnlyList<ContractCategory> Categories);
