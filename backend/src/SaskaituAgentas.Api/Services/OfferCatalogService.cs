using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public interface IOfferCatalogService
{
    Task<IReadOnlyList<AdminProviderResponse>> GetProvidersAsync(CancellationToken ct = default);
    Task<ServiceResult<AdminProviderResponse>> CreateProviderAsync(UpsertProviderRequest request, CancellationToken ct = default);
    Task<ServiceResult<AdminProviderResponse>> UpdateProviderAsync(Guid id, UpsertProviderRequest request, CancellationToken ct = default);
    Task<ServiceResult<bool>> DeleteProviderAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ServicePlanResponse>> GetPlansAsync(
        ContractCategory? category, Guid? providerId, bool activeOnly, CancellationToken ct = default);
    Task<ServiceResult<ServicePlanDetailResponse>> GetPlanAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<ServicePlanDetailResponse>> CreatePlanAsync(UpsertServicePlanRequest request, CancellationToken ct = default);
    Task<ServiceResult<ServicePlanDetailResponse>> UpdatePlanAsync(Guid id, UpsertServicePlanRequest request, CancellationToken ct = default);
    Task<bool> DeletePlanAsync(Guid id, CancellationToken ct = default);

    Task<ServiceResult<PlanPriceVersionResponse>> AddPriceAsync(Guid planId, UpsertPlanPriceVersionRequest request, CancellationToken ct = default);
    Task<ServiceResult<PlanPriceVersionResponse>> UpdatePriceAsync(Guid id, UpsertPlanPriceVersionRequest request, CancellationToken ct = default);
    Task<bool> DeletePriceAsync(Guid id, CancellationToken ct = default);
}

/// <summary>Pasiūlymų katalogo administravimas (OFF-02): teikėjai, jų planai ir kainų versijos su galiojimu ir šaltiniais.</summary>
public class OfferCatalogService(IOfferRepository offers, TimeProvider clock, ILogger<OfferCatalogService> logger) : IOfferCatalogService
{
    private const string ProviderNotFound = "Teikėjas nerastas.";
    private const string PlanNotFound = "Planas nerastas.";
    private const string PriceNotFound = "Kainos versija nerasta.";

    // --- Teikėjai ---

    public async Task<IReadOnlyList<AdminProviderResponse>> GetProvidersAsync(CancellationToken ct = default) =>
        (await offers.GetProvidersAsync(ct)).Select(ToResponse).ToList();

    public async Task<ServiceResult<AdminProviderResponse>> CreateProviderAsync(UpsertProviderRequest request, CancellationToken ct = default)
    {
        var name = request.Name.Trim();
        if (await offers.ProviderNameExistsAsync(name, null, ct))
            return ServiceResult<AdminProviderResponse>.Fail(ServiceError.Conflict, "Teikėjas tokiu pavadinimu jau yra.");

        var provider = new Provider { Id = Guid.CreateVersion7(), Name = name };
        Apply(provider, request);
        offers.AddProvider(provider);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Sukurtas teikėjas {ProviderId} „{Name}“", provider.Id, provider.Name);
        return ServiceResult<AdminProviderResponse>.Ok(ToResponse(new ProviderWithUsage(provider, 0, 0)));
    }

    public async Task<ServiceResult<AdminProviderResponse>> UpdateProviderAsync(Guid id, UpsertProviderRequest request, CancellationToken ct = default)
    {
        var provider = await offers.GetProviderAsync(id, ct);
        if (provider is null)
            return ServiceResult<AdminProviderResponse>.Fail(ServiceError.NotFound, ProviderNotFound);
        var name = request.Name.Trim();
        if (await offers.ProviderNameExistsAsync(name, id, ct))
            return ServiceResult<AdminProviderResponse>.Fail(ServiceError.Conflict, "Teikėjas tokiu pavadinimu jau yra.");

        provider.Name = name;
        Apply(provider, request);
        await offers.SaveChangesAsync(ct);
        var usage = await offers.GetProviderUsageAsync(id, ct);
        return ServiceResult<AdminProviderResponse>.Ok(ToResponse(usage!));
    }

    /// <summary>Trinti galima tik nenaudojamą teikėją; kitaip – išjungti (<c>isActive=false</c>).</summary>
    public async Task<ServiceResult<bool>> DeleteProviderAsync(Guid id, CancellationToken ct = default)
    {
        var usage = await offers.GetProviderUsageAsync(id, ct);
        if (usage is null)
            return ServiceResult<bool>.Fail(ServiceError.NotFound, ProviderNotFound);
        if (usage.PlanCount > 0 || usage.ContractCount > 0)
            return ServiceResult<bool>.Fail(ServiceError.Conflict,
                $"Teikėjas naudojamas ({usage.PlanCount} planų, {usage.ContractCount} sutarčių) – jį galima tik išjungti.");

        var provider = await offers.GetProviderAsync(id, ct);
        offers.RemoveProvider(provider!);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Ištrintas teikėjas {ProviderId}", id);
        return ServiceResult<bool>.Ok(true);
    }

    private static void Apply(Provider provider, UpsertProviderRequest request)
    {
        provider.Categories = request.Categories.Distinct().Order().ToList();
        provider.Website = Clean(request.Website);
        provider.IsActive = request.IsActive;
    }

    private static AdminProviderResponse ToResponse(ProviderWithUsage x) => new(
        x.Provider.Id, x.Provider.Name, x.Provider.Categories, x.Provider.Website, x.Provider.IsActive,
        x.PlanCount, x.ContractCount, x.Provider.CreatedAt, x.Provider.UpdatedAt);

    // --- Planai ---

    public async Task<IReadOnlyList<ServicePlanResponse>> GetPlansAsync(
        ContractCategory? category, Guid? providerId, bool activeOnly, CancellationToken ct = default)
    {
        var today = Today();
        return (await offers.GetPlansAsync(category, providerId, activeOnly, ct))
            .Select(p => ServicePlanResponse.From(p, today)).ToList();
    }

    public async Task<ServiceResult<ServicePlanDetailResponse>> GetPlanAsync(Guid id, CancellationToken ct = default)
    {
        var plan = await offers.GetPlanAsync(id, ct);
        return plan is null
            ? ServiceResult<ServicePlanDetailResponse>.Fail(ServiceError.NotFound, PlanNotFound)
            : ServiceResult<ServicePlanDetailResponse>.Ok(ToDetail(plan));
    }

    public async Task<ServiceResult<ServicePlanDetailResponse>> CreatePlanAsync(UpsertServicePlanRequest request, CancellationToken ct = default)
    {
        var plan = new ServicePlan { Id = Guid.CreateVersion7(), Name = "", SourceUrl = "" };
        var error = await ApplyAsync(plan, request, ct);
        if (error is not null) return ServiceResult<ServicePlanDetailResponse>.Fail(error.Value.Error, error.Value.Message);

        offers.AddPlan(plan);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Sukurtas planas {PlanId} „{Name}“", plan.Id, plan.Name);
        return ServiceResult<ServicePlanDetailResponse>.Ok(ToDetail(plan));
    }

    public async Task<ServiceResult<ServicePlanDetailResponse>> UpdatePlanAsync(Guid id, UpsertServicePlanRequest request, CancellationToken ct = default)
    {
        var plan = await offers.GetPlanAsync(id, ct);
        if (plan is null) return ServiceResult<ServicePlanDetailResponse>.Fail(ServiceError.NotFound, PlanNotFound);

        var error = await ApplyAsync(plan, request, ct);
        if (error is not null) return ServiceResult<ServicePlanDetailResponse>.Fail(error.Value.Error, error.Value.Message);

        await offers.SaveChangesAsync(ct);
        return ServiceResult<ServicePlanDetailResponse>.Ok(ToDetail(plan));
    }

    /// <summary>Ištrina planą su kainomis. Išsaugoti palyginimai lieka (juose – kopija).</summary>
    public async Task<bool> DeletePlanAsync(Guid id, CancellationToken ct = default)
    {
        var plan = await offers.GetPlanAsync(id, ct);
        if (plan is null) return false;
        offers.RemovePlan(plan);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Ištrintas planas {PlanId}", id);
        return true;
    }

    private async Task<(ServiceError Error, string Message)?> ApplyAsync(ServicePlan plan, UpsertServicePlanRequest r, CancellationToken ct)
    {
        var category = r.Category!.Value;
        var provider = await offers.GetProviderAsync(r.ProviderId!.Value, ct);
        if (provider is null)
            return (ServiceError.Validation, ProviderNotFound);
        if (!provider.Categories.Contains(category))
            return (ServiceError.Validation, "Teikėjas šios kategorijos paslaugų neteikia – pirma papildykite teikėjo kategorijas.");
        if (r.AvailableFrom is { } from && r.AvailableUntil is { } until && until < from)
            return (ServiceError.Validation, "Pasiūlymo pabaigos data negali būti ankstesnė už pradžią.");
        if (!IsHttpUrl(r.SourceUrl))
            return (ServiceError.Validation, "Šaltinio nuoroda turi būti http(s) adresas.");

        var name = r.Name.Trim();
        if (await offers.PlanNameExistsAsync(provider.Id, name, plan.Id, ct))
            return (ServiceError.Conflict, "Šis teikėjas jau turi planą tokiu pavadinimu.");

        plan.ProviderId = provider.Id;
        plan.Provider = provider;
        plan.Category = category;
        plan.Name = name;
        plan.Description = Clean(r.Description);
        plan.SourceUrl = r.SourceUrl.Trim();
        plan.IsActive = r.IsActive;
        plan.AvailableFrom = r.AvailableFrom;
        plan.AvailableUntil = r.AvailableUntil;
        plan.ContractTermMonths = r.ContractTermMonths;
        plan.EarlyTerminationFee = r.EarlyTerminationFee;
        plan.NewCustomersOnly = r.NewCustomersOnly;
        plan.Regions = (r.Regions ?? []).Select(x => x.Replace(';', ' ').Trim()).Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        plan.RequiresAvailabilityCheck = r.RequiresAvailabilityCheck;
        plan.Notes = Clean(r.Notes);

        // Parametrai – tik plano kategorijos; kiti išvalomi, kad neliktų pasenusių reikšmių pakeitus kategoriją.
        var electricity = category == ContractCategory.Electricity;
        var mobile = category == ContractCategory.Mobile;
        var internet = category == ContractCategory.Internet;
        plan.ElectricityPricing = electricity ? r.ElectricityPricing : null;
        plan.PriceFixedMonths = electricity ? r.PriceFixedMonths : null;
        plan.MaxAnnualConsumptionKwh = electricity ? r.MaxAnnualConsumptionKwh : null;
        plan.DataUnlimited = mobile && r.DataUnlimited;
        plan.DataGb = mobile && !r.DataUnlimited ? r.DataGb : null;
        plan.MinutesUnlimited = mobile && r.MinutesUnlimited;
        plan.DownloadMbps = internet ? r.DownloadMbps : null;
        plan.InternetTechnology = internet ? r.InternetTechnology : null;
        return null;
    }

    // --- Kainų versijos ---

    public async Task<ServiceResult<PlanPriceVersionResponse>> AddPriceAsync(
        Guid planId, UpsertPlanPriceVersionRequest request, CancellationToken ct = default)
    {
        var plan = await offers.GetPlanAsync(planId, ct);
        if (plan is null) return ServiceResult<PlanPriceVersionResponse>.Fail(ServiceError.NotFound, PlanNotFound);

        var version = new PlanPriceVersion { Id = Guid.CreateVersion7(), ServicePlanId = plan.Id, SourceUrl = "" };
        var error = Apply(version, plan, request);
        if (error is not null) return ServiceResult<PlanPriceVersionResponse>.Fail(ServiceError.Validation, error);

        offers.AddPriceVersion(version);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Planui {PlanId} pridėta kaina {PriceId} nuo {ValidFrom}", plan.Id, version.Id, version.ValidFrom);
        return ServiceResult<PlanPriceVersionResponse>.Ok(PlanPriceVersionResponse.From(version));
    }

    public async Task<ServiceResult<PlanPriceVersionResponse>> UpdatePriceAsync(
        Guid id, UpsertPlanPriceVersionRequest request, CancellationToken ct = default)
    {
        var version = await offers.GetPriceVersionAsync(id, ct);
        if (version is null) return ServiceResult<PlanPriceVersionResponse>.Fail(ServiceError.NotFound, PriceNotFound);

        var error = Apply(version, version.ServicePlan!, request);
        if (error is not null) return ServiceResult<PlanPriceVersionResponse>.Fail(ServiceError.Validation, error);

        await offers.SaveChangesAsync(ct);
        return ServiceResult<PlanPriceVersionResponse>.Ok(PlanPriceVersionResponse.From(version));
    }

    public async Task<bool> DeletePriceAsync(Guid id, CancellationToken ct = default)
    {
        var version = await offers.GetPriceVersionAsync(id, ct);
        if (version is null) return false;
        offers.RemovePriceVersion(version);
        await offers.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Validuoja ir pritaiko kainos versiją; grąžina klaidos pranešimą arba null.</summary>
    private static string? Apply(PlanPriceVersion version, ServicePlan plan, UpsertPlanPriceVersionRequest r)
    {
        var from = r.ValidFrom!.Value;
        if (r.ValidTo is { } to && to < from)
            return "Galiojimo pabaiga negali būti ankstesnė už pradžią.";
        if (!IsHttpUrl(r.SourceUrl))
            return "Šaltinio nuoroda turi būti http(s) adresas.";
        if (plan.Category == ContractCategory.Electricity && r.EnergyPricePerKwh is null)
            return "Elektros planui būtina kWh kaina.";
        if (plan.Category != ContractCategory.Electricity && r.EnergyPricePerKwh is not null)
            return "kWh kaina nurodoma tik elektros planams.";
        if ((r.DiscountedMonthlyFee is null) != (r.DiscountMonths is null))
            return "Nuolaidos kaina ir jos trukmė nurodomos kartu.";
        if (r.DiscountedMonthlyFee is { } discounted && discounted > r.MonthlyFee)
            return "Kaina su nuolaida negali būti didesnė už įprastą.";

        var overlap = plan.PriceVersions.FirstOrDefault(v => v.Id != version.Id && Overlaps(v, from, r.ValidTo));
        if (overlap is not null)
            return $"Persidengia su kaina, galiojančia nuo {overlap.ValidFrom:yyyy-MM-dd}" +
                   (overlap.ValidTo is { } end ? $" iki {end:yyyy-MM-dd}." : " (neribotai). Pirma nurodykite jos pabaigą.");

        version.ValidFrom = from;
        version.ValidTo = r.ValidTo;
        version.MonthlyFee = r.MonthlyFee!.Value;
        version.EnergyPricePerKwh = r.EnergyPricePerKwh;
        version.DiscountedMonthlyFee = r.DiscountedMonthlyFee;
        version.DiscountMonths = r.DiscountMonths;
        version.OneTimeFee = r.OneTimeFee;
        version.SourceUrl = r.SourceUrl.Trim();
        version.CheckedAt = r.CheckedAt!.Value;
        version.Notes = Clean(r.Notes);
        return null;
    }

    private static bool Overlaps(PlanPriceVersion v, DateOnly from, DateOnly? to) =>
        (v.ValidTo is not { } vTo || from <= vTo) && (to is not { } end || v.ValidFrom <= end);

    private ServicePlanDetailResponse ToDetail(ServicePlan plan) => new(
        ServicePlanResponse.From(plan, Today()),
        plan.PriceVersions.OrderByDescending(v => v.ValidFrom).Select(PlanPriceVersionResponse.From).ToList());

    private DateOnly Today() => LocalCalendar.Today(clock);

    private static bool IsHttpUrl(string value) =>
        Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
