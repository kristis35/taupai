using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Switching;

namespace SaskaituAgentas.Api.Services;

public class AdminService(
    IUserRepository users,
    IHouseholdRepository households,
    IAdminRepository admin,
    IContractRepository contracts,
    IDocumentService documents,
    ISwitchRequestService switchRequests,
    IRecommendationService recommendations,
    TimeProvider clock,
    ILogger<AdminService> logger) : IAdminService
{
    /// <summary>Laikotarpis „naujiems“ klientams, išsiųstoms rekomendacijoms ir besibaigiančioms sutartims.</summary>
    public const int PeriodDays = 30;

    /// <summary>Po kiek dienų plano kaina laikoma netikrinta per ilgai.</summary>
    public const int StalePriceDays = 30;

    public async Task<AdminUserListResponse> ListUsersAsync(string? search, int skip, int take, CancellationToken ct = default)
    {
        var (items, total) = await users.SearchAsync(search, Math.Max(0, skip), Math.Clamp(take, 1, 100), ct);
        return new AdminUserListResponse(items.Select(AdminUserResponse.From).ToList(), total);
    }

    public async Task<ServiceResult<AdminUserResponse>> SetRoleAsync(
        Guid actorId, Guid userId, UpdateUserRoleRequest request, CancellationToken ct = default)
    {
        if (actorId == userId && request.Role != UserRole.Admin)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.Validation, "Negalite atimti administratoriaus teisių patys sau.");

        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        if (user.Role != request.Role)
        {
            user.Role = request.Role;
            await users.SaveChangesAsync(ct);
            logger.LogInformation("Administratorius {ActorId} pakeitė vartotojo {UserId} vaidmenį į {Role}", actorId, userId, request.Role);
        }

        user.Household = await households.GetByIdAsync(user.HouseholdId, ct);
        return ServiceResult<AdminUserResponse>.Ok(AdminUserResponse.From(user));
    }

    public async Task<ServiceResult<AdminUserResponse>> ResetMfaAsync(Guid actorId, Guid userId, CancellationToken ct = default)
    {
        if (actorId == userId)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.Validation, "Savo MFA išjunkite nustatymuose.");

        var user = await users.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<AdminUserResponse>.Fail(ServiceError.NotFound, "Vartotojas nerastas.");

        AuthService.ClearMfa(user);
        await users.RevokeAllRefreshTokensAsync(user.Id, clock.GetUtcNow(), ct);
        await users.SaveChangesAsync(ct);
        logger.LogWarning("Administratorius {ActorId} išjungė vartotojo {UserId} MFA", actorId, userId);

        user.Household = await households.GetByIdAsync(user.HouseholdId, ct);
        return ServiceResult<AdminUserResponse>.Ok(AdminUserResponse.From(user));
    }

    public async Task<AdminDashboardResponse> GetDashboardAsync(CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var c = await admin.GetDashboardAsync(
            clock.GetUtcNow().AddDays(-PeriodDays), today, today.AddDays(PeriodDays), today.AddDays(-StalePriceDays), ct);

        var withActual = c.Completed.Where(x => x.ActualSavings is not null && x.ActualSavingsMonths is > 0).ToList();
        return new AdminDashboardResponse(
            c.Households, c.NewHouseholds, c.Users,
            c.Contracts,
            Enum.GetValues<ContractCategory>().Select(cat => new CategoryCount(cat, c.ContractsByCategory.GetValueOrDefault(cat))).ToList(),
            c.ContractsExpiringSoon, c.MonthlySpend,
            c.Documents, c.ExtractionsToVerify,
            c.SwitchRequestsByStatus.Values.Sum(),
            c.SwitchRequestsByStatus.Where(s => SwitchWorkflow.IsOpen(s.Key)).Sum(s => s.Value),
            Enum.GetValues<SwitchRequestStatus>()
                .Select(st => new SwitchStatusCount(st, c.SwitchRequestsByStatus.GetValueOrDefault(st))).ToList(),
            c.RecommendationDrafts, c.RecommendationsSent,
            c.ActivePlans, c.PlansWithStalePrices,
            c.Completed.Count,
            c.Completed.Sum(x => x.Savings),
            withActual.Count,
            Math.Round(withActual.Sum(x => x.ActualSavings!.Value / x.ActualSavingsMonths!.Value * 12), 2),
            c.Completed.Sum(x => x.ServiceFee ?? 0),
            c.Completed.Where(x => x.ServiceFeePaidOn is null).Sum(x => x.ServiceFee ?? 0),
            PeriodDays, StalePriceDays);
    }

    public async Task<AdminHouseholdListResponse> ListHouseholdsAsync(string? search, int skip, int take, CancellationToken ct = default)
    {
        var (items, total) = await admin.SearchHouseholdsAsync(search, Math.Max(0, skip), Math.Clamp(take, 1, 100), ct);
        return new AdminHouseholdListResponse(items.Select(o => new AdminHouseholdListItem(
            o.Household.Id, o.Household.Name, o.Household.City, o.MemberCount, o.OwnerName, o.OwnerEmail, o.ContractCount,
            o.MonthlySpend, o.DocumentCount, o.OpenSwitchRequests, o.Household.CreatedAt)).ToList(), total);
    }

    public async Task<AdminHouseholdDetailResponse?> GetHouseholdAsync(Guid householdId, CancellationToken ct = default)
    {
        var household = await admin.GetHouseholdAsync(householdId, ct);
        if (household is null) return null;

        var today = LocalCalendar.Today(clock);
        var contractList = await contracts.GetByHouseholdAsync(householdId, ct: ct);
        foreach (var m in household.Members) m.Household = household;
        return new AdminHouseholdDetailResponse(
            household.Id, household.Name, household.City, household.ResidentCount, household.RenewalReminderDays, household.CreatedAt,
            household.Members.OrderBy(m => m.HouseholdRole).ThenBy(m => m.CreatedAt).Select(AdminUserResponse.From).ToList(),
            contractList.Select(x => ContractResponse.From(x.Contract, x.DocumentCount, today, household.RenewalReminderDays)).ToList(),
            await documents.GetByHouseholdAsync(householdId, ct: ct),
            await switchRequests.ListAsync(householdId, null, ct),
            await recommendations.AdminListAsync(null, null, householdId, ct));
    }
}
