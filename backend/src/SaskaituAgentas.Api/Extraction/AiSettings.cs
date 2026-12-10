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

    /// <summary>Vienos Claude API užklausos laiko limitas (didelis skenuotas dokumentas apdorojamas ilgiau).</summary>
    [Range(typeof(TimeSpan), "00:00:30", "00:30:00")] public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromMinutes(5);

    // ---------- Apdorojimo užduotys ----------

    /// <summary>Kiek kartų bandoma apdoroti dokumentą, kol užduotis baigiama klaida (laikinos klaidos kartojamos).</summary>
    [Range(1, 10)] public int MaxAttempts { get; set; } = 4;

    /// <summary>Pauzė prieš pakartotinį bandymą; kiekvieną kartą dvigubinama (30 s, 1 min, 2 min…).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")] public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Ilgiausia pauzė tarp bandymų.</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")] public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Kiek laiko užduotis rezervuojama ją apdorojančiai API kopijai. Turi viršyti užklausų trukmę (su SDK
    /// pakartojimu); pasibaigus rezervacijai (pvz. kopija nukrito) užduotį perima kita.
    /// </summary>
    [Range(typeof(TimeSpan), "00:01:00", "02:00:00")] public TimeSpan JobLease { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Kas kiek laiko eilė tikrinama DB (nauja užduotis tame pačiame procese pažadina iš karto).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "00:10:00")] public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Pauzė prieš <paramref name="attempt"/>-ąjį pakartojimą (1 – pirmas pakartojimas).</summary>
    public TimeSpan RetryDelay(int attempt)
    {
        var delay = RetryBaseDelay * Math.Pow(2, Math.Clamp(attempt - 1, 0, 20));
        return delay < RetryMaxDelay ? delay : RetryMaxDelay;
    }

    public string? ResolveApiKey() =>
        !string.IsNullOrWhiteSpace(ApiKey) ? ApiKey : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") is { Length: > 0 } k ? k : null;

    public bool IsEnabled => ResolveApiKey() is not null;
}
