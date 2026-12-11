using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public record ProviderWithUsage(Provider Provider, int PlanCount, int ContractCount);

/// <summary>Pasiūlymų katalogas (teikėjai, planai, kainų versijos) ir išsaugoti palyginimai.</summary>
public interface IOfferRepository
{
    Task<IReadOnlyList<ProviderWithUsage>> GetProvidersAsync(CancellationToken ct = default);
    Task<Provider?> GetProviderAsync(Guid id, CancellationToken ct = default);
    Task<bool> ProviderNameExistsAsync(string name, Guid? exceptId, CancellationToken ct = default);
    Task<ProviderWithUsage?> GetProviderUsageAsync(Guid id, CancellationToken ct = default);
    void AddProvider(Provider provider);
    void RemoveProvider(Provider provider);

    /// <summary>Planai su teikėju ir kainomis (nesekami).</summary>
    Task<IReadOnlyList<ServicePlan>> GetPlansAsync(
        ContractCategory? category, Guid? providerId, bool activeOnly, CancellationToken ct = default);

    /// <summary>Planas su teikėju ir kainomis (sekamas pakeitimams).</summary>
    Task<ServicePlan?> GetPlanAsync(Guid id, CancellationToken ct = default);
    Task<bool> PlanNameExistsAsync(Guid providerId, string name, Guid? exceptId, CancellationToken ct = default);
    void AddPlan(ServicePlan plan);
    void RemovePlan(ServicePlan plan);

    /// <summary>Kainos versija su jos planu ir kitomis plano versijomis (sekama).</summary>
    Task<PlanPriceVersion?> GetPriceVersionAsync(Guid id, CancellationToken ct = default);
    void AddPriceVersion(PlanPriceVersion version);
    void RemovePriceVersion(PlanPriceVersion version);

    void AddRecommendation(Recommendation recommendation);

    /// <summary>Klientui matomi (išsiųsti) sutarties palyginimai, naujausi pirmi.</summary>
    Task<IReadOnlyList<Recommendation>> GetRecommendationsAsync(Guid householdId, Guid contractId, int take, CancellationToken ct = default);

    /// <summary>Klientui matomas (išsiųstas) palyginimas; juodraščiai negrąžinami.</summary>
    Task<Recommendation?> GetRecommendationAsync(Guid householdId, Guid id, CancellationToken ct = default);

    /// <summary>Visų namų ūkių palyginimai administratoriui (juodraščiai pirmi), su namų ūkiu ir sutartimi.</summary>
    Task<IReadOnlyList<Recommendation>> ListRecommendationsForAdminAsync(
        RecommendationStatus? status, RecommendationOrigin? origin, Guid? householdId, int take, CancellationToken ct = default);

    /// <summary>Bet kuris palyginimas (ir juodraštis) su namų ūkiu ir sutartimi (sekamas).</summary>
    Task<Recommendation?> GetRecommendationForAdminAsync(Guid id, CancellationToken ct = default);
    void RemoveRecommendation(Recommendation recommendation);

    Task SaveChangesAsync(CancellationToken ct = default);
}
