using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Teikėjas administravimo sąraše (su neaktyviais ir naudojimo skaičiais).</summary>
public record AdminProviderResponse(
    Guid Id,
    string Name,
    IReadOnlyList<ContractCategory> Categories,
    string? Website,
    bool IsActive,
    int PlanCount,
    int ContractCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public record UpsertProviderRequest(
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [Required, MinLength(1)] List<ContractCategory> Categories,
    [StringLength(300), Url] string? Website,
    bool IsActive = true);

public record PlanPriceVersionResponse(
    Guid Id,
    Guid ServicePlanId,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    decimal MonthlyFee,
    decimal? EnergyPricePerKwh,
    decimal? DiscountedMonthlyFee,
    int? DiscountMonths,
    decimal? OneTimeFee,
    string SourceUrl,
    DateOnly CheckedAt,
    string? Notes,
    DateTimeOffset UpdatedAt)
{
    public static PlanPriceVersionResponse From(PlanPriceVersion v) => new(
        v.Id, v.ServicePlanId, v.ValidFrom, v.ValidTo, v.MonthlyFee, v.EnergyPricePerKwh, v.DiscountedMonthlyFee,
        v.DiscountMonths, v.OneTimeFee, v.SourceUrl, v.CheckedAt, v.Notes, v.UpdatedAt);
}

/// <summary>Kainos versija. Visos sumos su PVM; elektrai – galutinė kaina su persiuntimu.</summary>
public record UpsertPlanPriceVersionRequest(
    [Required] DateOnly? ValidFrom,
    /// <summary>Paskutinė galiojimo diena (imtinai); null – neribotai.</summary>
    DateOnly? ValidTo,
    [Required, Range(0, 10000)] decimal? MonthlyFee,
    /// <summary>€/kWh – tik elektrai.</summary>
    [Range(0, 10)] decimal? EnergyPricePerKwh,
    [Range(0, 10000)] decimal? DiscountedMonthlyFee,
    /// <summary>Kiek pirmųjų mėnesių taikoma <see cref="DiscountedMonthlyFee"/>.</summary>
    [Range(1, 60)] int? DiscountMonths,
    /// <summary>Vienkartinis mokestis jungiantis (aktyvacija), €.</summary>
    [Range(0, 10000)] decimal? OneTimeFee,
    [Required, StringLength(500), Url] string SourceUrl,
    [Required] DateOnly? CheckedAt,
    [StringLength(1000)] string? Notes);

public record ServicePlanResponse(
    Guid Id,
    Guid ProviderId,
    string ProviderName,
    ContractCategory Category,
    string Name,
    string? Description,
    string SourceUrl,
    bool IsActive,
    DateOnly? AvailableFrom,
    DateOnly? AvailableUntil,
    int? ContractTermMonths,
    decimal? EarlyTerminationFee,
    bool NewCustomersOnly,
    IReadOnlyList<string> Regions,
    bool RequiresAvailabilityCheck,
    ElectricityPricing? ElectricityPricing,
    int? PriceFixedMonths,
    int? MaxAnnualConsumptionKwh,
    decimal? DataGb,
    bool DataUnlimited,
    bool MinutesUnlimited,
    int? DownloadMbps,
    InternetTechnology? InternetTechnology,
    string? Notes,
    /// <summary>Šiandien galiojanti kaina; jei tokios nėra – artimiausia būsima.</summary>
    PlanPriceVersionResponse? CurrentPrice,
    /// <summary>Naujausia kainos patikros data.</summary>
    DateOnly? LastCheckedAt,
    int PriceVersionCount,
    DateTimeOffset UpdatedAt)
{
    public static ServicePlanResponse From(ServicePlan p, DateOnly today)
    {
        var versions = p.PriceVersions.OrderBy(v => v.ValidFrom).ToList();
        var current = versions.FirstOrDefault(v => v.CoversDate(today)) ?? versions.FirstOrDefault(v => v.ValidFrom > today);
        return new(
            p.Id, p.ProviderId, p.Provider?.Name ?? "", p.Category, p.Name, p.Description, p.SourceUrl, p.IsActive,
            p.AvailableFrom, p.AvailableUntil, p.ContractTermMonths, p.EarlyTerminationFee, p.NewCustomersOnly, p.Regions,
            p.RequiresAvailabilityCheck, p.ElectricityPricing, p.PriceFixedMonths, p.MaxAnnualConsumptionKwh, p.DataGb,
            p.DataUnlimited, p.MinutesUnlimited, p.DownloadMbps, p.InternetTechnology, p.Notes,
            current is null ? null : PlanPriceVersionResponse.From(current),
            versions.Count == 0 ? null : versions.Max(v => v.CheckedAt),
            versions.Count, p.UpdatedAt);
    }
}

public record ServicePlanDetailResponse(ServicePlanResponse Plan, IReadOnlyList<PlanPriceVersionResponse> PriceVersions);

/// <summary>Plano sukūrimas / redagavimas. Parametrai pildomi pagal kategoriją, kiti ignoruojami (išvalomi).</summary>
public record UpsertServicePlanRequest(
    [Required] Guid? ProviderId,
    [Required] ContractCategory? Category,
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [StringLength(1000)] string? Description,
    [Required, StringLength(500), Url] string SourceUrl,
    bool IsActive,
    DateOnly? AvailableFrom,
    DateOnly? AvailableUntil,
    /// <summary>0 – be įsipareigojimo; null – nežinoma.</summary>
    [Range(0, 60)] int? ContractTermMonths,
    [Range(0, 10000)] decimal? EarlyTerminationFee,
    bool NewCustomersOnly,
    List<string>? Regions,
    bool RequiresAvailabilityCheck,
    ElectricityPricing? ElectricityPricing,
    [Range(1, 60)] int? PriceFixedMonths,
    [Range(1, 1000000)] int? MaxAnnualConsumptionKwh,
    [Range(0, 100000)] decimal? DataGb,
    bool DataUnlimited,
    bool MinutesUnlimited,
    [Range(1, 100000)] int? DownloadMbps,
    InternetTechnology? InternetTechnology,
    [StringLength(2000)] string? Notes);
