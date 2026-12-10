namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Namų ūkio įkeltas failas (sąskaita, sutartis). Gali būti susietas su konkrečia sutartimi; ištrynus sutartį
/// dokumentas lieka namų ūkyje be susiejimo. Pats failas laikomas saugykloje pagal <see cref="StorageKey"/>.
/// </summary>
public class Document
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    public Guid? ContractId { get; set; }
    public Contract? Contract { get; set; }

    /// <summary>Kas įkėlė (null – vartotojas ištrintas).</summary>
    public Guid? UploadedByUserId { get; set; }
    public User? UploadedByUser { get; set; }

    public DocumentType Type { get; set; }

    /// <summary>Originalus failo pavadinimas, rodomas vartotojui.</summary>
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }

    /// <summary>Failo raktas saugykloje (ne vartotojo pateiktas kelias).</summary>
    public required string StorageKey { get; set; }

    /// <summary>AI duomenų ištraukimas (jei buvo paleistas).</summary>
    public DocumentExtraction? Extraction { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
