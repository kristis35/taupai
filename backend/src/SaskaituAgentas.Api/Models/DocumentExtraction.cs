namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Dokumento (sąskaitos ar sutarties) duomenų ištraukimas AI pagalba. Vienas dokumentas – vienas ištraukimas;
/// paleidus iš naujo esamas įrašas perrašomas.
/// <list type="bullet">
/// <item>Apdorojimo užduotis (<see cref="Status"/>) vykdoma fone: laikinos klaidos kartojamos (<see cref="NextAttemptAt"/>),
/// apdorojanti kopija rezervuoja įrašą iki <see cref="LockedUntil"/>.</item>
/// <item>AI rezultatas (<see cref="ResultJson"/>) saugomas nekeičiamas kartu su AI patikimumu
/// (<see cref="Confidence"/>, <see cref="UncertainFields"/>).</item>
/// <item>Vartotojo patikra (<see cref="VerificationStatus"/>): patvirtinti ar pataisyti duomenys saugomi atskirai
/// (<see cref="VerifiedResultJson"/>), pakeisti laukai – <see cref="CorrectedFields"/>.</item>
/// </list>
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

    /// <summary>
    /// Klaidos aprašymas vartotojui (be vidinių detalių). Kai <see cref="Status"/> – <c>Pending</c>, tai paskutinio
    /// nepavykusio bandymo klaida (bus bandoma dar kartą).
    /// </summary>
    public string? Error { get; set; }

    public ExtractionErrorCode? ErrorCode { get; set; }

    // ---------- AI patikimumas ----------

    /// <summary>Bendras AI patikimumas (iš rezultato <c>confidence</c>). Null – neapdorota.</summary>
    public ExtractionConfidence? Confidence { get; set; }

    /// <summary>Laukai (kelias, pvz. <c>pricing.monthlyCost</c>), kurių reikšme AI nėra tikras.</summary>
    public List<string> UncertainFields { get; set; } = [];

    // ---------- Vartotojo patikra ----------

    public VerificationStatus VerificationStatus { get; set; } = VerificationStatus.Unverified;

    /// <summary>Vartotojo patvirtinti / pataisyti duomenys (ta pati schema kaip <see cref="ResultJson"/>).</summary>
    public string? VerifiedResultJson { get; set; }

    /// <summary>Laukai, kuriuos vartotojas pakeitė lyginant su AI rezultatu.</summary>
    public List<string> CorrectedFields { get; set; } = [];

    public DateTimeOffset? VerifiedAt { get; set; }

    /// <summary>Kas patikrino (null – vartotojas ištrintas arba dar nepatikrinta).</summary>
    public Guid? VerifiedByUserId { get; set; }
    public User? VerifiedByUser { get; set; }

    /// <summary>Kada patikrinti duomenys perkelti į susietą sutartį.</summary>
    public DateTimeOffset? AppliedToContractAt { get; set; }

    // ---------- Apdorojimo užduotis ----------

    public string? Model { get; set; }
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    /// <summary>Pradėtų apdorojimo bandymų skaičius.</summary>
    public int Attempts { get; set; }

    /// <summary>Ne anksčiau kaip kada vykdyti (kartojant po laikinos klaidos). Null – iš karto.</summary>
    public DateTimeOffset? NextAttemptAt { get; set; }

    /// <summary>
    /// Iki kada įrašas rezervuotas apdorojančiai API kopijai. Jei ji nukrito, pasibaigus rezervacijai užduotį
    /// perima kita.
    /// </summary>
    public DateTimeOffset? LockedUntil { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public enum ExtractionStatus
{
    /// <summary>Laukia eilėje (taip pat – laukia pakartotinio bandymo po laikinos klaidos).</summary>
    Pending,
    Processing,
    Completed,
    Failed,
}

/// <summary>Klaidos rūšis – pagal ją sprendžiama, ar kartoti, ir ką rodyti vartotojui.</summary>
public enum ExtractionErrorCode
{
    /// <summary>AI paslauga perkrauta ar laikinai nepasiekiama (kartojama).</summary>
    AiUnavailable,
    /// <summary>AI raktas nenustatytas ar netinkamas.</summary>
    AiNotConfigured,
    /// <summary>AI paslauga atmetė užklausą (nekartojama).</summary>
    AiError,
    /// <summary>AI grąžino netinkamą atsakymą (kartojama).</summary>
    InvalidResponse,
    /// <summary>AI atsisakė apdoroti dokumentą.</summary>
    Refused,
    /// <summary>Dokumentas per didelis ar per sudėtingas.</summary>
    TooLarge,
    /// <summary>Failo tipas ar turinys netinkamas AI.</summary>
    UnsupportedFile,
    /// <summary>Failo nėra saugykloje.</summary>
    FileMissing,
    /// <summary>Vartotojas atšaukė laukiančią užduotį.</summary>
    Cancelled,
    /// <summary>Netikėta klaida (kartojama).</summary>
    Unexpected,
}

public enum ExtractionConfidence
{
    Low,
    Medium,
    High,
}

/// <summary>Vartotojo patikros būsena.</summary>
public enum VerificationStatus
{
    /// <summary>AI duomenys dar nepatikrinti.</summary>
    Unverified,
    /// <summary>Vartotojas patvirtino AI duomenis nepakeitęs.</summary>
    Confirmed,
    /// <summary>Vartotojas pataisė bent vieną reikšmę ir patvirtino.</summary>
    Corrected,
    /// <summary>Vartotojas pažymėjo, kad duomenys netinkami (pvz. ne tas dokumentas).</summary>
    Rejected,
}

public enum ExtractionTextSource
{
    /// <summary>Tekstas ištrauktas iš PDF teksto sluoksnio ir siųstas AI kaip tekstas.</summary>
    PdfText,

    /// <summary>Failas (skenuotas PDF ar nuotrauka) siųstas AI tiesiogiai – AI pats atpažįsta tekstą.</summary>
    File,
}
