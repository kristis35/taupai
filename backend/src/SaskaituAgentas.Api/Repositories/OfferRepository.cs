using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

public class OfferRepository(AppDbContext db) : IOfferRepository
{
    public async Task<IReadOnlyList<ProviderWithUsage>> GetProvidersAsync(CancellationToken ct = default) =>
        await db.Providers.AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new ProviderWithUsage(p, p.Plans.Count, p.Contracts.Count))
            .ToListAsync(ct);

    public Task<Provider?> GetProviderAsync(Guid id, CancellationToken ct = default) =>
        db.Providers.FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<bool> ProviderNameExistsAsync(string name, Guid? exceptId, CancellationToken ct = default) =>
        db.Providers.AnyAsync(p => p.Name.ToLower() == name.ToLower() && p.Id != exceptId, ct);

    public Task<ProviderWithUsage?> GetProviderUsageAsync(Guid id, CancellationToken ct = default) =>
        db.Providers.AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => new ProviderWithUsage(p, p.Plans.Count, p.Contracts.Count))
            .FirstOrDefaultAsync(ct);

    public void AddProvider(Provider provider) => db.Providers.Add(provider);
    public void RemoveProvider(Provider provider) => db.Providers.Remove(provider);

    public async Task<IReadOnlyList<ServicePlan>> GetPlansAsync(
        ContractCategory? category, Guid? providerId, bool activeOnly, CancellationToken ct = default)
    {
        var query = db.ServicePlans.AsNoTracking().Include(p => p.Provider).Include(p => p.PriceVersions).AsSplitQuery();
        if (category is { } c) query = query.Where(p => p.Category == c);
        if (providerId is { } id) query = query.Where(p => p.ProviderId == id);
        if (activeOnly) query = query.Where(p => p.IsActive && p.Provider!.IsActive);
        return await query.OrderBy(p => p.Category).ThenBy(p => p.Provider!.Name).ThenBy(p => p.Name).ToListAsync(ct);
    }

    public Task<ServicePlan?> GetPlanAsync(Guid id, CancellationToken ct = default) =>
        db.ServicePlans.Include(p => p.Provider).Include(p => p.PriceVersions).AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<bool> PlanNameExistsAsync(Guid providerId, string name, Guid? exceptId, CancellationToken ct = default) =>
        db.ServicePlans.AnyAsync(p => p.ProviderId == providerId && p.Name.ToLower() == name.ToLower() && p.Id != exceptId, ct);

    public void AddPlan(ServicePlan plan) => db.ServicePlans.Add(plan);
    public void RemovePlan(ServicePlan plan) => db.ServicePlans.Remove(plan);

    public Task<PlanPriceVersion?> GetPriceVersionAsync(Guid id, CancellationToken ct = default) =>
        db.PlanPriceVersions
            .Include(v => v.ServicePlan!).ThenInclude(p => p.PriceVersions)
            .Include(v => v.ServicePlan!).ThenInclude(p => p.Provider)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.Id == id, ct);

    public void AddPriceVersion(PlanPriceVersion version) => db.PlanPriceVersions.Add(version);
    public void RemovePriceVersion(PlanPriceVersion version) => db.PlanPriceVersions.Remove(version);

    public void AddRecommendation(Recommendation recommendation) => db.Recommendations.Add(recommendation);

    public async Task<IReadOnlyList<Recommendation>> GetRecommendationsAsync(
        Guid householdId, Guid contractId, int take, CancellationToken ct = default) =>
        await db.Recommendations.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.ContractId == contractId && r.Status == RecommendationStatus.Sent)
            .OrderByDescending(r => r.SentAt ?? r.CreatedAt)
            .Take(take)
            .ToListAsync(ct);

    public Task<Recommendation?> GetRecommendationAsync(Guid householdId, Guid id, CancellationToken ct = default) =>
        db.Recommendations.AsNoTracking().Include(r => r.Contract)
            .FirstOrDefaultAsync(r => r.HouseholdId == householdId && r.Id == id && r.Status == RecommendationStatus.Sent, ct);

    public async Task<IReadOnlyList<Recommendation>> ListRecommendationsForAdminAsync(
        RecommendationStatus? status, RecommendationOrigin? origin, Guid? householdId, int take, CancellationToken ct = default)
    {
        var query = db.Recommendations.AsNoTracking().Include(r => r.Household).Include(r => r.Contract).AsQueryable();
        if (status is { } s) query = query.Where(r => r.Status == s);
        if (origin is { } o) query = query.Where(r => r.Origin == o);
        if (householdId is { } h) query = query.Where(r => r.HouseholdId == h);
        // Juodraščiai pirmi, tada naujausi.
        return await query
            .OrderBy(r => r.Status == RecommendationStatus.Draft ? 0 : 1)
            .ThenByDescending(r => r.SentAt ?? r.CreatedAt)
            .Take(take)
            .ToListAsync(ct);
    }

    public Task<Recommendation?> GetRecommendationForAdminAsync(Guid id, CancellationToken ct = default) =>
        db.Recommendations.Include(r => r.Household).Include(r => r.Contract)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    public void RemoveRecommendation(Recommendation recommendation) => db.Recommendations.Remove(recommendation);

    public Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);
}
