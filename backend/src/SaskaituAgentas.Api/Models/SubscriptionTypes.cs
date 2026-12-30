namespace SaskaituAgentas.Api.Models;

/// <summary>TV ir prenumeratų rūšis (NEXT-03) – pagal ją ieškoma persidengiančių paslaugų.</summary>
public enum SubscriptionKind
{
    /// <summary>Filmai ir serialai internetu (Netflix, Go3, Disney+ ...).</summary>
    VideoStreaming,

    /// <summary>Muzika (Spotify, YouTube Music, Apple Music ...).</summary>
    Music,

    /// <summary>Televizijos paketas (kabelinė, IPTV, Telia Play TV ...).</summary>
    TvPackage,

    /// <summary>Sportas (transliacijos).</summary>
    Sports,

    Gaming,

    /// <summary>Debesų saugykla (iCloud, Google One ...).</summary>
    Cloud,

    /// <summary>Naujienos, žurnalai, knygos.</summary>
    News,

    Software,
    Fitness,
    Other,
}

/// <summary>Kaip dažnai mokama. Sutarties <c>MonthlyCost</c> visada – mėnesio ekvivalentas.</summary>
public enum BillingCycle
{
    Monthly,
    Quarterly,
    Annual,
}

/// <summary>Kaip dažnai paslauga naudojama (nurodo vartotojas) – nenaudojamas prenumeratas siūloma atsisakyti.</summary>
public enum UsageFrequency
{
    Unknown,
    Daily,
    Weekly,
    Monthly,

    /// <summary>Kelis kartus per metus.</summary>
    Rarely,
    Never,
}

/// <summary>
/// Vartotojo pažymėtas sutarties atsisakymas (pvz. nenaudojamos prenumeratos) – įskaičiuojamas į sutaupymus (NEXT-05)
/// kaip vartotojo nurodytas, nepatikrintas sutaupymas.
/// </summary>
public class ContractCancellation
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    public ContractCategory Category { get; set; }
    public SubscriptionKind? SubscriptionKind { get; set; }
    public required string ProviderName { get; set; }
    public string? PlanName { get; set; }

    /// <summary>Kiek kainavo per mėnesį – tiek sutaupoma kas mėnesį.</summary>
    public decimal MonthlyCost { get; set; }

    public DateOnly CancelledOn { get; set; }

    /// <summary>Iš kokios įžvalgos (pvz. „Unused“), jei atsisakyta pagal rekomendaciją.</summary>
    public string? Reason { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
