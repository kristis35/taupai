using System.Buffers.Binary;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Exceptions;

namespace SaskaituAgentas.Api.Storage;

/// <summary>
/// Turinio patikra po tipo nustatymo („magic bytes“): atmetami failai, kurių tipas tik apsimestinis (pvz. PNG be
/// IHDR), PDF su vykdomuoju turiniu (JavaScript, paleidimo veiksmai, įterpti failai), slaptažodžiu apsaugoti ar per
/// dideli PDF ir neįprastai didelės raiškos paveikslėliai. Virusus tikrina <see cref="IVirusScanner"/>.
/// </summary>
public static class ContentInspector
{
    /// <summary>Daugiau puslapių sąskaitai ar sutarčiai nereikia (ir Claude API PDF riba – 100 puslapių).</summary>
    public const int MaxPdfPages = 100;

    /// <summary>Didžiausias paveikslėlio kraštinės ilgis pikseliais (apsauga nuo „dekompresijos bombų“).</summary>
    public const int MaxImageSide = 12_000;

    // PDF vardai, reiškiantys vykdomąjį ar įterptą turinį. Sąskaitose ir sutartyse jų nebūna.
    private static readonly string[] ActivePdfNames = ["/JavaScript", "/JS", "/Launch", "/EmbeddedFile", "/EmbeddedFiles", "/RichMedia", "/XFA"];

    /// <summary>Klaidos pranešimas vartotojui arba null, jei failas tinkamas.</summary>
    public static string? Inspect(byte[] content, string contentType) => contentType switch
    {
        FileSignature.Pdf => InspectPdf(content),
        FileSignature.Png => InspectPng(content),
        FileSignature.Jpeg => InspectJpeg(content),
        _ => "Nepalaikomas failo tipas.",
    };

    private static string? InspectPdf(byte[] content)
    {
        if (ContainsActivePdfName(content))
            return "PDF faile yra vykdomojo turinio (pvz. JavaScript) arba įterptų failų. Išsaugokite dokumentą kaip " +
                   "paprastą PDF (pvz. „Spausdinti → Išsaugoti kaip PDF“) ir įkelkite dar kartą.";
        try
        {
            using var pdf = PdfDocument.Open(content);
            if (pdf.NumberOfPages > MaxPdfPages)
                return $"PDF per ilgas – daugiausia {MaxPdfPages} puslapių.";
        }
        catch (PdfDocumentEncryptedException)
        {
            return "PDF apsaugotas slaptažodžiu. Įkelkite neapsaugotą kopiją.";
        }
        catch (Exception)
        {
            // Nestandartinis, bet ne kenksmingas PDF – PdfPig jo neperskaito, bet AI gali skaityti patį failą.
        }
        return null;
    }

    /// <summary>Ieško PDF vardų (<c>/JavaScript</c> ir kt.) nesuspaustoje failo dalyje.</summary>
    internal static bool ContainsActivePdfName(ReadOnlySpan<byte> content)
    {
        foreach (var name in ActivePdfNames)
        {
            var token = Encoding.ASCII.GetBytes(name);
            var rest = content;
            int index;
            while ((index = rest.IndexOf(token)) >= 0)
            {
                var end = index + token.Length;
                // Vardas turi baigtis skirtuku (ne „/JSON“ ar „/JSomething“).
                if (end >= rest.Length || IsPdfDelimiter(rest[end])) return true;
                rest = rest[end..];
            }
        }
        return false;
    }

    private static bool IsPdfDelimiter(byte b) =>
        b is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or (byte)'\f' or 0
            or (byte)'/' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']' or (byte)'(' or (byte)')';

    private static string? InspectPng(byte[] content)
    {
        // 8 B parašas, tada pirmas blokas privalo būti IHDR: ilgis (4) + "IHDR" + plotis (4) + aukštis (4).
        if (content.Length < 33 || !content.AsSpan(12, 4).SequenceEqual("IHDR"u8))
            return "PNG failas sugadintas.";
        var width = BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(16, 4));
        var height = BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(20, 4));
        return CheckDimensions(width, height);
    }

    private static string? InspectJpeg(byte[] content)
    {
        // Ieškome SOF žymos (kadro antraštės) su matmenimis.
        var i = 2;
        while (i + 9 < content.Length)
        {
            if (content[i] != 0xFF) return "JPG failas sugadintas.";
            var marker = content[i + 1];
            if (marker == 0xFF) { i++; continue; }
            if (marker is 0xD8 or 0x01 || marker is >= 0xD0 and <= 0xD7) { i += 2; continue; }
            var length = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(i + 2, 2));
            if (length < 2) return "JPG failas sugadintas.";
            if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
            {
                var height = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(i + 5, 2));
                var width = BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(i + 7, 2));
                return CheckDimensions(width, height);
            }
            if (marker == 0xDA) break; // vaizdo duomenys prasidėjo be SOF
            i += 2 + length;
        }
        return "JPG failas sugadintas.";
    }

    private static string? CheckDimensions(uint width, uint height)
    {
        if (width == 0 || height == 0) return "Paveikslėlis sugadintas.";
        if (width > MaxImageSide || height > MaxImageSide)
            return $"Paveikslėlio raiška per didelė (daugiausia {MaxImageSide}×{MaxImageSide} px).";
        return null;
    }
}
