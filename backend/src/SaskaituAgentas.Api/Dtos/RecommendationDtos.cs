using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Palyginimo kriterijai. Visi neprivalomi; netaikomi kategorijai laukai ignoruojami.</summary>
public record CreateRecommendationRequest(
    /// <summary>Elektros suvartojimas per mėnesį, kWh. Nenurodžius – 150 kWh (LEA vidutinio būsto prielaida).</summary>
    [Range(1, 20000)] decimal? MonthlyKwh,
    /// <summary>Mažiausias mobiliųjų duomenų kiekis, GB/mėn.</summary>
    [Range(0, 100000)] decimal? MinDataGb,
    bool RequireUnlimitedData,
    /// <summary>Mažiausia interneto sparta, Mb/s.</summary>
    [Range(1, 100000)] int? MinDownloadMbps,
    /// <summary>Ilgiausias priimtinas naujo plano įsipareigojimas, mėn.; 0 – tik be įsipareigojimo.</summary>
    [Range(0, 60)] int? MaxContractTermMonths,
    /// <summary>Tinkamos elektros kainodaros; tuščia – visos.</summary>
    List<ElectricityPricing>? ElectricityPricing,
    /// <summary>
    /// Kada keisti teikėją. Nenurodžius – nuo kito mėnesio pirmos dienos. Palyginimas prasideda šios datos mėnesio
    /// pirmąją dieną (jei data ne mėnesio pradžia – nuo kito mėnesio).
    /// </summary>
    DateOnly? SwitchDate);

/// <summary>Skaičiavimo prielaidos – išsaugomos kartu su rezultatu (OFF-06).</summary>
public record CalculationAssumptions(
    DateOnly CalculatedOn,
    DateOnly SwitchDate,
    DateOnly PeriodStart,
    int Months,
    /// <summary>Elektrai – kWh per mėnesį; kitoms paslaugoms null.</summary>
    decimal? MonthlyKwh,
    /// <summary>Iš kur paimtas suvartojimas: „user“ – nurodė vartotojas, „default“ – numatytoji prielaida.</summary>
    string? MonthlyKwhSource,
    decimal CurrentMonthlyCost,
    decimal? CurrentMonthlyCostAfterDiscount,
    DateOnly? CurrentDiscountEndDate,
    DateOnly? CurrentContractEndDate,
    bool TerminationFeeApplied,
    decimal SwitchingFee,
    bool PricesIncludeVat,
    IReadOnlyList<string> Notes);

/// <summary>Vieno pasiūlymo palyginimas su dabartine sutartimi.</summary>
public record OfferComparison(
    Guid PlanId,
    Guid ProviderId,
    string ProviderName,
    string PlanName,
    string? Description,
    string SourceUrl,
    string PriceSourceUrl,
    DateOnly PriceCheckedAt,
    int? ContractTermMonths,
    decimal? EarlyTerminationFee,
    bool NewCustomersOnly,
    ElectricityPricing? ElectricityPricing,
    int? PriceFixedMonths,
    decimal? DataGb,
    bool DataUnlimited,
    bool MinutesUnlimited,
    int? DownloadMbps,
    InternetTechnology? InternetTechnology,
    string? Notes,
    /// <summary>Pirmo mėnesio mėnesio mokestis ir kWh kaina.</summary>
    decimal MonthlyFee,
    decimal? EnergyPricePerKwh,
    decimal? OneTimeFee,
    OfferCostBreakdown Cost,
    /// <summary>Sutaupymas per laikotarpį (dabartinė kaina − pasiūlymo kaina); neigiamas – brangiau.</summary>
    decimal Savings,
    decimal SavingsPercent,
    IReadOnlyList<string> Warnings);

public record ExcludedOffer(Guid PlanId, string ProviderName, string PlanName, IReadOnlyList<string> Reasons);

/// <summary>Išsaugotas rezultatas (JSON).</summary>
public record RecommendationResult(
    CurrentCostBreakdown Current,
    IReadOnlyList<OfferComparison> Offers,
    IReadOnlyList<ExcludedOffer> Excluded);

public record RecommendationResponse(
    Guid Id,
    Guid ContractId,
    ContractCategory Category,
    string CurrentProviderName,
    string? CurrentPlanName,
    DateTimeOffset CreatedAt,
    DateOnly PeriodStart,
    int Months,
    decimal CurrentCost,
    decimal? BestSavings,
    int EligibleCount,
    CreateRecommendationRequest Criteria,
    CalculationAssumptions Assumptions,
    CurrentCostBreakdown Current,
    /// <summary>Tinkami pasiūlymai, pigiausi pirmi (klientui – be administratoriaus paslėptų).</summary>
    IReadOnlyList<OfferComparison> Offers,
    IReadOnlyList<ExcludedOffer> Excluded,
    RecommendationOrigin Origin,
    RecommendationStatus Status,
    /// <summary>Kada administratorius išsiuntė klientui (kliento palyginimams – null).</summary>
    DateTimeOffset? SentAt,
    /// <summary>Administratoriaus komentaras klientui.</summary>
    string? AdminNote,
    /// <summary>Administratoriaus rekomenduojamas pasiūlymas.</summary>
    Guid? RecommendedPlanId);

public record RecommendationSummaryResponse(
    Guid Id,
    Guid ContractId,
    ContractCategory Category,
    DateTimeOffset CreatedAt,
    DateOnly PeriodStart,
    int Months,
    decimal CurrentCost,
    decimal? BestSavings,
    int EligibleCount,
    RecommendationOrigin Origin,
    DateTimeOffset? SentAt)
{
    public static RecommendationSummaryResponse From(Recommendation r) => new(
        r.Id, r.ContractId, r.Category, r.CreatedAt, r.PeriodStart, r.Months, r.CurrentCost, r.BestSavings, r.EligibleCount,
        r.Origin, r.SentAt);
}

// --- Administratoriaus rekomendacijos (ADM-04) ---

/// <summary>Naujas administratoriaus rekomendacijos juodraštis kliento sutarčiai.</summary>
public record AdminCreateRecommendationRequest(
    [Required] Guid HouseholdId,
    [Required] Guid ContractId,
    /// <summary>Kriterijai; nenurodžius – numatytieji.</summary>
    CreateRecommendationRequest? Criteria);

/// <summary>Juodraščio taisymas: ką rodyti klientui, ką rekomenduoti ir komentaras.</summary>
public record AdminUpdateRecommendationRequest(
    Guid? RecommendedPlanId,
    List<Guid>? HiddenPlanIds,
    [StringLength(2000)] string? AdminNote);

public record AdminRecommendationListItem(
    Guid Id,
    Guid HouseholdId,
    string HouseholdName,
    Guid ContractId,
    ContractCategory Category,
    string CurrentProviderName,
    string? CurrentPlanName,
    RecommendationOrigin Origin,
    RecommendationStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? SentAt,
    decimal CurrentCost,
    /// <summary>Iš klientui matomų pasiūlymų.</summary>
    decimal? BestSavings,
    int EligibleCount,
    string? RecommendedOffer);

/// <summary>Rekomendacija administratoriui: visi pasiūlymai (ir paslėpti) bei peržiūros informacija.</summary>
public record AdminRecommendationResponse(
    RecommendationResponse Recommendation,
    Guid HouseholdId,
    string HouseholdName,
    /// <summary>Dabartiniai sutarties duomenys (kriterijų formai).</summary>
    ContractResponse? Contract,
    IReadOnlyList<Guid> HiddenPlanIds,
    string? CreatedByName,
    string? ReviewedByName,
    /// <summary>Iki kada skaičiavimas laikomas galiojančiu (vėliau prieš siunčiant reikia perskaičiuoti).</summary>
    DateOnly ValidUntil,
    bool CanEdit);
