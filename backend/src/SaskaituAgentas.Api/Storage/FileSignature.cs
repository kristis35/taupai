namespace SaskaituAgentas.Api.Storage;

/// <summary>
/// Nustato failo tipą pagal turinio pradžią („magic bytes“), o ne pagal kliento nurodytą pavadinimą ar
/// <c>Content-Type</c>. Leidžiami tik PDF, JPEG ir PNG.
/// </summary>
public static class FileSignature
{
    public const string Pdf = "application/pdf";
    public const string Jpeg = "image/jpeg";
    public const string Png = "image/png";

    /// <summary>Kiek pirmų baitų reikia tipui nustatyti.</summary>
    public const int HeaderLength = 8;

    private static readonly byte[] PdfMagic = "%PDF-"u8.ToArray();
    private static readonly byte[] JpegMagic = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PdfMagic)) return Pdf;
        if (header.StartsWith(PngMagic)) return Png;
        if (header.StartsWith(JpegMagic)) return Jpeg;
        return null;
    }

    /// <summary>Plėtinys, atitinkantis tikrąjį turinio tipą.</summary>
    public static string ExtensionFor(string contentType) => contentType switch
    {
        Pdf => ".pdf",
        Png => ".png",
        Jpeg => ".jpg",
        _ => "",
    };
}
