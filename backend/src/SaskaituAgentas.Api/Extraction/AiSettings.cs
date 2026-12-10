using System.ComponentModel.DataAnnotations;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>AI (Claude API) nustatymai dokumentų duomenų ištraukimui.</summary>
public class AiSettings
{
    public const string Section = "Ai";

    /// <summary>
    /// Anthropic API raktas. Tuščias – naudojamas <c>ANTHROPIC_API_KEY</c> aplinkos kintamasis; jei nėra ir jo,
    /// ištraukimas išjungtas (API vis tiek startuoja).
    /// </summary>
    public string? ApiKey { get; set; }

    [Required] public string Model { get; set; } = "claude-opus-5-5";

    /// <summary>Kiek dokumentų apdorojama vienu metu.</summary>
    [Range(1, 16)] public int MaxConcurrency { get; set; } = 2;

    /// <summary>
    /// Mažiausias PDF teksto sluoksnio ilgis (be tarpų), nuo kurio AI siunčiamas tekstas. Trumpesnis – PDF
    /// laikomas skenuotu ir AI siunčiamas pats failas.
    /// </summary>
    [Range(0, 100_000)] public int MinPdfTextChars { get; set; } = 200;

    /// <summary>Ilgiausias AI siunčiamas PDF tekstas (simboliais). Ilgesniam dokumentui siunčiamas failas.</summary>
    [Range(1_000, 2_000_000)] public int MaxPdfTextChars { get; set; } = 200_000;

    /// <summary>Didžiausias tiesiogiai AI siunčiamo failo dydis (API užklausos riba – 32 MB su base64).</summary>
    [Range(1, 24 * 1024 * 1024)] public long MaxFileBytesForAi { get; set; } = 20 * 1024 * 1024;

    public string? ResolveApiKey() =>
        !string.IsNullOrWhiteSpace(ApiKey) ? ApiKey : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is { Length: > 0 } k ? k : null;

    public bool IsEnabled => ResolveApiKey() is not null;
}
