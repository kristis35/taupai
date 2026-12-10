using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>Dokumento teksto ištraukimas be AI (PDF teksto sluoksnis).</summary>
public interface IDocumentTextExtractor
{
    /// <summary>
    /// PDF teksto sluoksnis (puslapiai atskirti antraštėmis). Null – failas ne PDF, sugadintas arba užšifruotas.
    /// Skenuotam PDF grąžinamas tuščias ar beveik tuščias tekstas.
    /// </summary>
    string? ExtractText(byte[] content, string contentType);
}

public class PdfPigTextExtractor(ILogger<PdfPigTextExtractor> logger) : IDocumentTextExtractor
{
    public string? ExtractText(byte[] content, string contentType)
    {
        if (contentType != "application/pdf") return null;
        try
        {
            using var pdf = PdfDocument.Open(content);
            var text = new StringBuilder();
            foreach (var page in pdf.GetPages())
            {
                text.Append("--- Puslapis ").Append(page.Number).AppendLine(" ---");
                text.AppendLine(ContentOrderTextExtractor.GetText(page).Trim());
            }
            return text.ToString();
        }
        catch (Exception e)
        {
            // Pvz. užšifruotas ar nestandartinis PDF – tada AI skaitys patį failą.
            logger.LogInformation(e, "Nepavyko nuskaityti PDF teksto sluoksnio");
            return null;
        }
    }

    /// <summary>Prasmingų (ne tarpų ir ne puslapių antraščių) simbolių skaičius.</summary>
    public static int MeaningfulLength(string text) =>
        text.Split('\n').Where(l => !l.StartsWith("--- Puslapis ")).Sum(l => l.Count(c => !char.IsWhiteSpace(c)));
}
