using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record DocumentResponse(
    Guid Id,
    Guid? ContractId,
    DocumentType Type,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTimeOffset CreatedAt)
{
    public static DocumentResponse From(Document d) =>
        new(d.Id, d.ContractId, d.Type, d.FileName, d.ContentType, d.SizeBytes, d.CreatedAt);
}
