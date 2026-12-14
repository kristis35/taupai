namespace SaskaituAgentas.Api.Models;

/// <summary>Kainų šaltinio formatas (kuris skaitytuvas naudojamas).</summary>
public enum PriceSourceKind
{
    /// <summary>ENTSO-E Transparency Platform REST API: Lietuvos (LT) elektros biržos (Nord Pool) paros prieš kainos.</summary>
    EntsoeDayAhead,

    /// <summary>Tiekėjo / partnerio kainoraščio srautas JSON formatu (aprašytas docs/kainorasciu-saltiniai.md).</summary>
    JsonFeed,

    /// <summary>Tas pats srautas CSV formatu.</summary>
    CsvFeed,
}

/// <summary>Kuo remiantis duomenis leidžiama gauti automatiškai. Be pagrindo šaltinis nekuriamas.</summary>
public enum PriceSourcePermission
{
    /// <summary>Oficiali vieša API, kurios sąlygos leidžia automatinę prieigą (pvz. ENTSO-E su prieigos raktu).</summary>
    OfficialApi,

    /// <summary>Atvirieji duomenys su licencija, leidžiančia pakartotinį naudojimą.</summary>
    OpenData,

    /// <summary>Rašytinis susitarimas su tiekėju / partneriu (jis pats teikia srautą).</summary>
    ProviderAgreement,
}

/// <summary>
/// Automatinio kainų gavimo šaltinis (NEXT-04). Imama tik iš šaltinių, kurie tai leidžia: būtinas leidimo pagrindas,
/// tikrinamas robots.txt, užklausos – su identifikuojančiu User-Agent ir ne dažniau nei <see cref="IntervalHours"/>.
/// Gauti pokyčiai tampa pasiūlymais, kuriuos patvirtina administratorius (nebent <see cref="AutoApply"/>).
/// </summary>
public class PriceSource
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public PriceSourceKind Kind { get; set; }

    /// <summary>Srauto adresas (ENTSO-E – API bazinis adresas). Tik https.</summary>
    public required string Url { get; set; }

    /// <summary>Teikėjas, kurio planus atnaujina srautas (JSON / CSV). ENTSO-E – null.</summary>
    public Guid? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    public PriceSourcePermission Permission { get; set; }

    /// <summary>Leidimo įrodymas: sąlygų nuoroda, sutarties numeris ir pan. Privaloma.</summary>
    public required string PermissionNote { get; set; }

    public bool IsEnabled { get; set; } = true;

    /// <summary>Taikyti pokyčius iš karto, be administratoriaus patvirtinimo (tik patikimiems srautams).</summary>
    public bool AutoApply { get; set; }

    public int IntervalHours { get; set; } = 24;

    public DateTimeOffset? LastRunAt { get; set; }
    public PriceImportStatus? LastStatus { get; set; }
    public string? LastError { get; set; }

    /// <summary>HTTP sąlyginės užklausos (nekeitus turinio – 304, niekas neapdorojama).</summary>
    public string? ETag { get; set; }
    public string? LastModified { get; set; }
    public string? LastContentHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public bool IsDue(DateTimeOffset now) => IsEnabled && (LastRunAt is not { } last || last.AddHours(IntervalHours) <= now);
}

public enum PriceImportStatus
{
    Succeeded,

    /// <summary>Turinys nepasikeitė (HTTP 304 arba ta pati maiša).</summary>
    Unchanged,

    /// <summary>robots.txt draudžia – nieko negauta.</summary>
    BlockedByRobots,
    Failed,
}

/// <summary>Vienas šaltinio nuskaitymas.</summary>
public class PriceImportRun
{
    public Guid Id { get; set; }
    public Guid PriceSourceId { get; set; }
    public PriceSource? PriceSource { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public PriceImportStatus Status { get; set; }

    /// <summary>Kiek įrašų rasta sraute.</summary>
    public int ItemCount { get; set; }

    /// <summary>Kiek sukurta kainų pokyčių pasiūlymų.</summary>
    public int ProposalCount { get; set; }

    /// <summary>Įspėjimai: nesusieti planai, praleistos eilutės ir pan. (JSON masyvas).</summary>
    public string? WarningsJson { get; set; }
    public string? Error { get; set; }

    /// <summary>Kas paleido: null – automatiškai.</summary>
    public Guid? TriggeredByUserId { get; set; }
}

public enum PriceProposalStatus
{
    Pending,
    Applied,
    Rejected,

    /// <summary>Atsirado naujesnis to paties plano pasiūlymas.</summary>
    Superseded,
}

/// <summary>Iš šaltinio gauta nauja plano kaina, kuri skiriasi nuo katalogo. Patvirtinus – sukuriama kainos versija.</summary>
public class PriceChangeProposal
{
    public Guid Id { get; set; }
    public Guid PriceSourceId { get; set; }
    public PriceSource? PriceSource { get; set; }
    public Guid PriceImportRunId { get; set; }
    public Guid ServicePlanId { get; set; }
    public ServicePlan? ServicePlan { get; set; }

    public DateOnly ValidFrom { get; set; }
    public DateOnly? ValidTo { get; set; }
    public decimal MonthlyFee { get; set; }
    public decimal? EnergyPricePerKwh { get; set; }
    public decimal? DiscountedMonthlyFee { get; set; }
    public int? DiscountMonths { get; set; }
    public decimal? OneTimeFee { get; set; }

    /// <summary>Dabartinė katalogo kaina tą dieną (palyginimui), €/mėn.</summary>
    public decimal? CurrentMonthlyFee { get; set; }
    public decimal? CurrentEnergyPricePerKwh { get; set; }

    /// <summary>Kaip apskaičiuota (pvz. „Biržos vidurkis 2026-11: 98,40 €/MWh × 1,21 + 0,12 €/kWh“).</summary>
    public string? Explanation { get; set; }

    public required string SourceUrl { get; set; }

    public PriceProposalStatus Status { get; set; } = PriceProposalStatus.Pending;
    public Guid? DecidedByUserId { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }

    /// <summary>Patvirtinus sukurta kainos versija.</summary>
    public Guid? PlanPriceVersionId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Mėnesio vidutinė elektros biržos kaina (be PVM), €/MWh, prekybos zonai.</summary>
public class MarketPriceMonth
{
    public Guid Id { get; set; }

    /// <summary>Prekybos zona, pvz. „LT“.</summary>
    public required string Area { get; set; }

    /// <summary>Mėnesio pirmoji diena.</summary>
    public DateOnly Month { get; set; }

    public decimal AveragePriceEurMwh { get; set; }

    /// <summary>Kiek laiko intervalų (valandų / ketvirčių) įskaičiuota.</summary>
    public int PointCount { get; set; }

    /// <summary>Ar mėnuo jau pasibaigęs ir visi duomenys gauti.</summary>
    public bool IsComplete { get; set; }

    public Guid? PriceSourceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
