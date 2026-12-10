namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Dokumento (sąskaitos ar sutarties) duomenų ištraukimas AI pagalba. Vienas dokumentas – vienas ištraukimas;
/// paleidus iš naujo esamas įrašas perrašomas. Apdorojama fone (<see cref="Status"/>).
/// </summary>
public class DocumentExtraction
{
    public Guid Id { get; set; }

    public Guid DocumentId { get; set; }
    public Document? Document { get; set; }

    /// <summary>Paslaugos rūšis, pagal kurią parinkta ištraukimo schema (elektra, mobilusis ryšys, internetas).</summary>
    public ContractCategory Category { get; set; }

    public ExtractionStatus Status { get; set; }

    /// <summary>Kaip gautas dokumento tekstas: PDF teksto sluoksnis ar AI skaito patį failą (skenuotas PDF, nuotrauka).</summary>
    public ExtractionTextSource? TextSource { get; set; }

    /// <summary>PDF teksto sluoksnis (jei buvo) – saugomas pakartotiniam ištraukimui ir patikrai.</summary>
    public string? ExtractedText { get; set; }

    /// <summary>Ištraukti duomenys (JSON pagal kategorijos schemą). Null – dar neapdorota arba nepavyko.</summary>
    public string? ResultJson { get; set; }

    /// <summary>Klaidos aprašymas vartotojui (be vidinių detalių).</summary>
    public string? Error { get; set; }

    public string? Model { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int Attempts { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public enum ExtractionStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
}

public enum ExtractionTextSource
{
    /// <summary>Tekstas ištrauktas iš PDF teksto sluoksnio ir siųstas AI kaip tekstas.</summary>
    PdfText,

    /// <summary>Failas (skenuotas PDF ar nuotrauka) siųstas AI tiesiogiai – AI pats atpažįsta tekstą.</summary>
    File,
}
