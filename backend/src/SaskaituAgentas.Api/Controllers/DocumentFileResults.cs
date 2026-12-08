using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Controllers;

internal static class DocumentFileResults
{
    /// <summary>
    /// Atiduoda dokumento turinį: <c>inline</c> peržiūrai arba <c>attachment</c> atsisiuntimui. Atsakymai neišsaugomi
    /// tarpinėse talpyklose, naršyklė neturi spėlioti tipo, o atsisiunčiamas failas atidaromas izoliuotai (CSP sandbox).
    /// </summary>
    public static FileStreamResult ToFileResult(this ControllerBase controller, DocumentContent content, bool download)
    {
        var headers = controller.Response.Headers;
        headers.CacheControl = "private, no-store";
        headers.XContentTypeOptions = "nosniff";
        headers["Cross-Origin-Resource-Policy"] = "same-site";
        if (download) headers.ContentSecurityPolicy = "sandbox";

        var disposition = new ContentDispositionHeaderValue(download ? "attachment" : "inline")
        {
            FileName = AsciiFallback(content.Document.FileName),
            FileNameStar = content.Document.FileName,
        };
        headers.ContentDisposition = disposition.ToString();

        return controller.File(content.Stream, content.Document.ContentType, enableRangeProcessing: true);
    }

    /// <summary>ASCII pavadinimas seniems klientams (pvz. „sąskaita.pdf“ → „saskaita.pdf“).</summary>
    private static string AsciiFallback(string fileName)
    {
        var normalized = fileName.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (c < 128 && c != '"' && c != '\\') sb.Append(c);
            else if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append('_');
        }
        return sb.ToString();
    }
}
