using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record AdminUserResponse(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid HouseholdId,
    string HouseholdName,
    HouseholdRole HouseholdRole,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    bool MfaEnabled)
{
    public static AdminUserResponse From(User u) => new(
        u.Id, u.Email, u.FullName, u.Role, u.HouseholdId, u.Household?.Name ?? "", u.HouseholdRole, u.LastLoginAt, u.CreatedAt,
        u.MfaEnabled);
}

public record AdminUserListResponse(IReadOnlyList<AdminUserResponse> Items, int Total);

public record UpdateUserRoleRequest([Required, EnumDataType(typeof(UserRole))] UserRole Role);

// --- Apžvalga (ADM-01) ---

public record CategoryCount(ContractCategory Category, int Count);

public record SwitchStatusCount(SwitchRequestStatus Status, int Count);

public record AdminDashboardResponse(
    int Households,
    /// <summary>Per paskutines <see cref="PeriodDays"/> dienas.</summary>
    int NewHouseholds,
    int Users,
    int Contracts,
    IReadOnlyList<CategoryCount> ContractsByCategory,
    /// <summary>Sutartys, kurių pabaiga per artimiausias <see cref="PeriodDays"/> dienas.</summary>
    int ContractsExpiringSoon,
    /// <summary>Visų sutarčių mėnesio kainų suma, €.</summary>
    decimal MonthlySpend,
    int Documents,
    /// <summary>AI ištraukimai, kurių klientas dar nepatikrino.</summary>
    int ExtractionsToVerify,
    int SwitchRequests,
    int OpenSwitchRequests,
    IReadOnlyList<SwitchStatusCount> SwitchRequestsByStatus,
    int RecommendationDrafts,
    /// <summary>Administratoriaus išsiųstos rekomendacijos per <see cref="PeriodDays"/> dienas.</summary>
    int RecommendationsSent,
    int ActivePlans,
    /// <summary>Aktyvūs planai, kurių kaina netikrinta ilgiau nei <see cref="StalePriceDays"/> dienų.</summary>
    int PlansWithStalePrices,
    int CompletedSwitches,
    /// <summary>Užbaigtų keitimų numatytas sutaupymas (pagal kliento patvirtintas suvestines), €.</summary>
    decimal ExpectedSavings,
    /// <summary>Užbaigti keitimai, kuriems užregistruotas faktinis sutaupymas.</summary>
    int CompletedWithActualSavings,
    /// <summary>Užregistruotas faktinis sutaupymas, perskaičiuotas 12 mėn., €.</summary>
    decimal ActualAnnualSavings,
    decimal ServiceFees,
    decimal ServiceFeesUnpaid,
    int PeriodDays,
    int StalePriceDays);

// --- Klientai (ADM-02) ---

public record AdminHouseholdListItem(
    Guid Id,
    string Name,
    string? City,
    int MemberCount,
    string? OwnerName,
    string? OwnerEmail,
    int ContractCount,
    decimal MonthlySpend,
    int DocumentCount,
    int OpenSwitchRequests,
    DateTimeOffset CreatedAt);

public record AdminHouseholdListResponse(IReadOnlyList<AdminHouseholdListItem> Items, int Total);

/// <summary>Kliento (namų ūkio) peržiūra administratoriui. Kiekviena peržiūra žurnaluojama.</summary>
public record AdminHouseholdDetailResponse(
    Guid Id,
    string Name,
    string? City,
    int? ResidentCount,
    int RenewalReminderDays,
    DateTimeOffset CreatedAt,
    IReadOnlyList<AdminUserResponse> Members,
    IReadOnlyList<ContractResponse> Contracts,
    IReadOnlyList<DocumentResponse> Documents,
    IReadOnlyList<SwitchRequestListItem> SwitchRequests,
    IReadOnlyList<AdminRecommendationListItem> Recommendations);
