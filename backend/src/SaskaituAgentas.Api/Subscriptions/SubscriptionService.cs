using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Subscriptions;

public record UpdateUsageRequest([Required] UsageFrequency Usage);

public record CancelContractRequest(
    /// <summary>Kada atsisakyta; numatytai šiandien.</summary>
    DateOnly? CancelledOn,
    [StringLength(100)] string? Reason);

public record ContractCancellationResponse(
    Guid Id, ContractCategory Category, SubscriptionKind? SubscriptionKind, string ProviderName, string? PlanName,
    decimal MonthlyCost, DateOnly CancelledOn, string? Reason)
{
    public static ContractCancellationResponse From(ContractCancellation c) =>
        new(c.Id, c.Category, c.SubscriptionKind, c.ProviderName, c.PlanName, c.MonthlyCost, c.CancelledOn, c.Reason);
}

public record SubscriptionAnalysisResponse(SubscriptionAnalysis Analysis, IReadOnlyList<ContractCancellationResponse> Cancelled);

public interface ISubscriptionService
{
    Task<SubscriptionAnalysisResponse> AnalyzeAsync(Guid householdId, CancellationToken ct = default);
    Task<ServiceResult<bool>> UpdateUsageAsync(Guid householdId, Guid contractId, UsageFrequency usage, CancellationToken ct = default);

    /// <summary>Pažymi, kad sutarties atsisakyta: sutartis pašalinama, o atsisakymas įskaičiuojamas į sutaupymus.</summary>
    Task<ServiceResult<ContractCancellationResponse>> CancelContractAsync(Guid householdId, Guid userId, Guid contractId, CancelContractRequest request, CancellationToken ct = default);

    /// <summary>Atšaukia atsisakymo įrašą (pvz. pažymėta per klaidą). Sutartis neatkuriama.</summary>
    Task<bool> DeleteCancellationAsync(Guid householdId, Guid cancellationId, CancellationToken ct = default);

    /// <summary>Aktyvūs TV ir prenumeratų katalogo planai su šiandienos kaina.</summary>
    Task<IReadOnlyList<CatalogSubscriptionPlan>> LoadCatalogAsync(DateOnly today, CancellationToken ct = default);
}

public class SubscriptionService(AppDbContext db, TimeProvider clock) : ISubscriptionService
{
    public async Task<SubscriptionAnalysisResponse> AnalyzeAsync(Guid householdId, CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var contracts = await db.Contracts.AsNoTracking().Where(c => c.HouseholdId == householdId).ToListAsync(ct);
        var catalog = await LoadCatalogAsync(today, ct);
        var cancelled = await db.Set<ContractCancellation>().AsNoTracking().Where(c => c.HouseholdId == householdId)
            .OrderByDescending(c => c.CancelledOn).ToListAsync(ct);
        return new SubscriptionAnalysisResponse(
            SubscriptionAnalyzer.Analyze(contracts, catalog, today),
            cancelled.Select(ContractCancellationResponse.From).ToList());
    }

    public async Task<IReadOnlyList<CatalogSubscriptionPlan>> LoadCatalogAsync(DateOnly today, CancellationToken ct = default)
    {
        var plans = await db.ServicePlans.AsNoTracking().Include(p => p.Provider).Include(p => p.PriceVersions)
            .Where(p => (p.Category == ContractCategory.Tv || p.Category == ContractCategory.Subscription)
                        && p.IsActive && p.Provider!.IsActive
                        && (p.AvailableFrom == null || p.AvailableFrom <= today)
                        && (p.AvailableUntil == null || p.AvailableUntil >= today))
            .ToListAsync(ct);
        return plans
            .Select(p => (Plan: p, Version: p.PriceVersions.FirstOrDefault(v => v.CoversDate(today))
                                            ?? p.PriceVersions.Where(v => v.ValidFrom <= today).MaxBy(v => v.ValidFrom)))
            .Where(x => x.Version is not null)
            .Select(x => new CatalogSubscriptionPlan(x.Plan, x.Version!.DiscountedMonthlyFee is { } d && x.Version.DiscountMonths is null ? d : x.Version.MonthlyFee))
            .ToList();
    }

    public async Task<ServiceResult<bool>> UpdateUsageAsync(Guid householdId, Guid contractId, UsageFrequency usage, CancellationToken ct = default)
    {
        var contract = await db.Contracts.FirstOrDefaultAsync(c => c.Id == contractId && c.HouseholdId == householdId, ct);
        if (contract is null) return ServiceResult<bool>.Fail(ServiceError.NotFound, "Sutartis nerasta.");
        contract.Usage = usage;
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<ContractCancellationResponse>> CancelContractAsync(
        Guid householdId, Guid userId, Guid contractId, CancelContractRequest request, CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var contract = await db.Contracts.FirstOrDefaultAsync(c => c.Id == contractId && c.HouseholdId == householdId, ct);
        if (contract is null) return ServiceResult<ContractCancellationResponse>.Fail(ServiceError.NotFound, "Sutartis nerasta.");
        if (request.CancelledOn is { } on && (on > today.AddDays(31) || on < today.AddYears(-1)))
            return ServiceResult<ContractCancellationResponse>.Fail(ServiceError.Validation, "Neteisinga atsisakymo data.");
        if (await db.SwitchRequests.AnyAsync(r => r.ContractId == contractId
                && r.Status != SwitchRequestStatus.Completed && r.Status != SwitchRequestStatus.Cancelled, ct))
            return ServiceResult<ContractCancellationResponse>.Fail(ServiceError.Conflict,
                "Šiai sutarčiai vykdoma keitimo užklausa – pirma ją atšaukite.");

        var cancellation = new ContractCancellation
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            Category = contract.Category,
            SubscriptionKind = contract.SubscriptionKind,
            ProviderName = contract.ProviderName,
            PlanName = contract.PlanName,
            MonthlyCost = ContractPricing.MonthlyCostOn(contract, today),
            CancelledOn = request.CancelledOn ?? today,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            CreatedByUserId = userId,
        };
        db.Add(cancellation);
        db.Contracts.Remove(contract);
        await db.SaveChangesAsync(ct);
        return ServiceResult<ContractCancellationResponse>.Ok(ContractCancellationResponse.From(cancellation));
    }

    public async Task<bool> DeleteCancellationAsync(Guid householdId, Guid cancellationId, CancellationToken ct = default) =>
        await db.Set<ContractCancellation>().Where(c => c.Id == cancellationId && c.HouseholdId == householdId).ExecuteDeleteAsync(ct) > 0;
}
