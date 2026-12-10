using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record DocumentResponse(
    Guid Id,
    Guid? ContractId,
    DocumentType Type,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    ExtractionStatus? ExtractionStatus,
    /// <summary>AI duomenų patikros būsena (null – ištraukimas nepaleistas).</summary>
    VerificationStatus? VerificationStatus)
{
    /// <remarks>Ištraukimo laukai užpildomi, jei užklausoje įkeltas <see cref="Document.Extraction"/>.</remarks>
    public static DocumentResponse From(Document d) =>
        new(d.Id, d.ContractId, d.Type, d.FileName, d.ContentType, d.SizeBytes, d.CreatedAt, d.Extraction?.Status,
            d.Extraction?.VerificationStatus);
}

/// <summary>Dokumento įkėlimas (<c>multipart/form-data</c>).</summary>
public class UploadDocumentRequest
{
    /// <summary>PDF, JPG arba PNG failas. Tipas nustatomas pagal turinį, ne pagal pavadinimą.</summary>
    [Required] public IFormFile? File { get; set; }

    [Required, EnumDataType(typeof(DocumentType))] public DocumentType? Type { get; set; }

    /// <summary>Neprivaloma: sutartis, su kuria susieti dokumentą (turi priklausyti tam pačiam namų ūkiui).</summary>
    public Guid? ContractId { get; set; }
}

/// <summary>Atidarytas dokumento turinys atidavimui klientui.</summary>
public sealed record DocumentContent(Document Document, Stream Stream);
