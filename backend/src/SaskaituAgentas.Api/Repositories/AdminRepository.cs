using Microsoft.EntityFrameworkCore;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Repositories;

/// <summary>Namų ūkis administratoriaus sąraše su suvestiniais skaičiais.</summary>
public record HouseholdOverview(
    Household Household,
    int MemberCount,
    string? OwnerName,
    string? OwnerEmail,
    int ContractCount,
    decimal MonthlySpend,
    int DocumentCount,
    int OpenSwitchRequests);

/// <summary>Užbaigto keitimo skaičiai suvestinei.</summary>
public record CompletedSwitchFigures(
    decimal Savings, int Months, decimal? ActualSavings, int? ActualSavingsMonths, decimal? ServiceFee, DateOnly? ServiceFeePaidOn);

public record DashboardCounts(
    int Households,
    int NewHouseholds,
    int Users,
    int Contracts,
    IReadOnlyDictionary<ContractCategory, int> ContractsByCategory,
    int ContractsExpiringSoon,
    decimal MonthlySpend,
    int Documents,
    int ExtractionsToVerify,
    IReadOnlyDictionary<SwitchRequestStatus, int> SwitchRequestsByStatus,
    int RecommendationDrafts,
    int RecommendationsSent,
    int ActivePlans,
    int PlansWithStalePrices,
    IReadOnlyList<CompletedSwitchFigures> Completed);

/// <summary>Administravimo suvestinės ir klientų paieška (visi namų ūkiai).</summary>
public interface IAdminRepository
{
    /// <param name="since">Nuo kada skaičiuoti „naujus“ namų ūkius ir išsiųstas rekomendacijas.</param>
    /// <param name="expiringUntil">Sutartys, kurių pabaiga tarp <paramref name="today"/> ir šios datos.</param>
    /// <param name="staleBefore">Aktyvūs planai, kurių naujausia kaina tikrinta anksčiau.</param>
    Task<DashboardCounts> GetDashboardAsync(
        DateTimeOffset since, DateOnly today, DateOnly expiringUntil, DateOnly staleBefore, CancellationToken ct = default);

    /// <summary>Namų ūkiai (naujausi pirmi); <paramref name="search"/> – pavadinimas, miestas, nario vardas ar el. paštas.</summary>
    Task<(IReadOnlyList<HouseholdOverview> Items, int Total)> SearchHouseholdsAsync(
        string? search, int skip, int take, CancellationToken ct = default);

    Task<Household?> GetHouseholdAsync(Guid id, CancellationToken ct = default);
}

public class AdminRepository(AppDbContext db) : IAdminRepository
{
    private static readonly SwitchRequestStatus[] Closed = [SwitchRequestStatus.Completed, SwitchRequestStatus.Cancelled];

    public async Task<DashboardCounts> GetDashboardAsync(
        DateTimeOffset since, DateOnly today, DateOnly expiringUntil, DateOnly staleBefore, CancellationToken ct = default)
    {
        // Atskiros užklausos: DbContext nepalaiko lygiagrečių užklausų.
        var households = await db.Households.CountAsync(ct);
        var newHouseholds = await db.Households.CountAsync(h => h.CreatedAt >= since, ct);
        var users = await db.Users.CountAsync(ct);

        var byCategory = await db.Contracts.GroupBy(c => c.Category)
            .Select(g => new { g.Key, Count = g.Count(), Spend = g.Sum(c => c.MonthlyCost) })
            .ToListAsync(ct);
        var expiring = await db.Contracts.CountAsync(c => c.EndDate != null && c.EndDate >= today && c.EndDate <= expiringUntil, ct);

        var documents = await db.Documents.CountAsync(ct);
        var toVerify = await db.DocumentExtractions.CountAsync(
            e => e.Status == ExtractionStatus.Completed && e.VerificationStatus == VerificationStatus.Unverified, ct);

        var byStatus = await db.SwitchRequests.GroupBy(r => r.Status)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var drafts = await db.Recommendations.CountAsync(r => r.Status == RecommendationStatus.Draft, ct);
        var sent = await db.Recommendations.CountAsync(
            r => r.Origin == RecommendationOrigin.Admin && r.Status == RecommendationStatus.Sent && r.SentAt >= since, ct);

        var activePlans = await db.ServicePlans.CountAsync(p => p.IsActive, ct);
        var stalePlans = await db.ServicePlans.CountAsync(
            p => p.IsActive && (!p.PriceVersions.Any() || p.PriceVersions.Max(v => v.CheckedAt) < staleBefore), ct);

        var completed = await db.SwitchRequests.AsNoTracking()
            .Where(r => r.Status == SwitchRequestStatus.Completed)
            .Select(r => new CompletedSwitchFigures(
                r.Savings, r.Months, r.ActualSavings, r.ActualSavingsMonths, r.ServiceFee, r.ServiceFeePaidOn))
            .ToListAsync(ct);

        return new DashboardCounts(
            households, newHouseholds, users,
            byCategory.Sum(c => c.Count), byCategory.ToDictionary(c => c.Key, c => c.Count), expiring,
            byCategory.Sum(c => c.Spend),
            documents, toVerify,
            byStatus.ToDictionary(s => s.Key, s => s.Count),
            drafts, sent, activePlans, stalePlans, completed);
    }

    public async Task<(IReadOnlyList<HouseholdOverview> Items, int Total)> SearchHouseholdsAsync(
        string? search, int skip, int take, CancellationToken ct = default)
    {
        var query = db.Households.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = LikePattern.Contains(search);
            query = query.Where(h =>
                EF.Functions.ILike(h.Name, pattern)
                || (h.City != null && EF.Functions.ILike(h.City, pattern))
                || h.Members.Any(m => EF.Functions.ILike(m.Email, pattern) || EF.Functions.ILike(m.FullName, pattern)));
        }

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderByDescending(h => h.CreatedAt)
            .Skip(skip)
            .Take(take)
            .Select(h => new
            {
                Household = h,
                MemberCount = h.Members.Count,
                Owner = h.Members.Where(m => m.HouseholdRole == HouseholdRole.Owner).OrderBy(m => m.CreatedAt)
                    .Select(m => new { m.FullName, m.Email }).FirstOrDefault(),
                ContractCount = h.Contracts.Count,
                MonthlySpend = h.Contracts.Sum(c => (decimal?)c.MonthlyCost) ?? 0,
                DocumentCount = h.Documents.Count,
                OpenSwitchRequests = db.SwitchRequests.Count(r => r.HouseholdId == h.Id && !Closed.Contains(r.Status)),
            })
            .ToListAsync(ct);

        return (rows.Select(r => new HouseholdOverview(
            r.Household, r.MemberCount, r.Owner?.FullName, r.Owner?.Email, r.ContractCount, r.MonthlySpend, r.DocumentCount,
            r.OpenSwitchRequests)).ToList(), total);
    }

    public Task<Household?> GetHouseholdAsync(Guid id, CancellationToken ct = default) =>
        db.Households.AsNoTracking().Include(h => h.Members).FirstOrDefaultAsync(h => h.Id == id, ct);
}
