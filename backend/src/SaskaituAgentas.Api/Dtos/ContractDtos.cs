using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record ContractResponse(
    Guid Id,
    Guid HouseholdId,
    ContractCategory Category,
    Guid? ProviderId,
    string ProviderName,
    string? PlanName,
    string? ContractNumber,
    decimal MonthlyCost,
    DateOnly? StartDate,
    DateOnly? EndDate,
    /// <summary>Iki kada galioja nuolaida (imtinai).</summary>
    DateOnly? DiscountEndDate,
    /// <summary>Kaina pasibaigus nuolaidai.</summary>
    decimal? MonthlyCostAfterDiscount,
    /// <summary>Dienų iki nuolaidos pabaigos (neigiama – jau pasibaigė); null – nuolaidos nėra.</summary>
    int? DaysUntilDiscountEnd,
    /// <summary>Šiandien mokama kaina: pasibaigus nuolaidai – <see cref="MonthlyCostAfterDiscount"/>, kitaip <see cref="MonthlyCost"/>.</summary>
    decimal CurrentMonthlyCost,
    decimal? TerminationFee,
    string? TerminationTerms,
    string? Notes,
    /// <summary>Apskaičiuota pagal pabaigos datą ir namų ūkio <c>renewalReminderDays</c>.</summary>
    ContractStatus Status,
    /// <summary>Dienų iki pabaigos (neigiama – jau pasibaigė); null – neterminuota.</summary>
    int? DaysUntilEnd,
    int DocumentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    SubscriptionKind? SubscriptionKind = null,
    BillingCycle BillingCycle = BillingCycle.Monthly,
    UsageFrequency Usage = UsageFrequency.Unknown)
{
    public static ContractResponse From(Contract c, int documentCount, DateOnly today, int reminderDays)
    {
        int? daysUntilEnd = c.EndDate is { } end ? end.DayNumber - today.DayNumber : null;
        var status = daysUntilEnd switch
        {
            null => ContractStatus.Active,
            < 0 => ContractStatus.Expired,
            var d when d <= reminderDays => ContractStatus.ExpiringSoon,
            _ => ContractStatus.Active,
        };

        int? daysUntilDiscountEnd = c.DiscountEndDate is { } discountEnd ? discountEnd.DayNumber - today.DayNumber : null;

        return new(
            c.Id, c.HouseholdId, c.Category, c.ProviderId, c.ProviderName, c.PlanName, c.ContractNumber,
            c.MonthlyCost, c.StartDate, c.EndDate, c.DiscountEndDate, c.MonthlyCostAfterDiscount, daysUntilDiscountEnd,
            ContractPricing.MonthlyCostOn(c, today), c.TerminationFee, c.TerminationTerms,
            c.Notes, status, daysUntilEnd, documentCount, c.CreatedAt, c.UpdatedAt, c.SubscriptionKind, c.BillingCycle, c.Usage);
    }
}

/// <summary>Detali sutarties peržiūra: sutartis, jos teikėjas iš katalogo (jei yra) ir susieti dokumentai.</summary>
public record ContractDetailResponse(
    ContractResponse Contract,
    ProviderResponse? Provider,
    IReadOnlyList<DocumentResponse> Documents);

/// <summary>
/// Sutarties sukūrimas / redagavimas. Teikėjas nurodomas <see cref="ProviderId"/> (iš <c>GET /api/providers</c>)
/// arba, jei jo kataloge nėra, laisvu tekstu <see cref="ProviderName"/>.
/// </summary>
public record UpsertContractRequest(
    [Required] ContractCategory? Category,
    Guid? ProviderId,
    [StringLength(200)] string? ProviderName,
    [StringLength(200)] string? PlanName,
    [StringLength(100)] string? ContractNumber,
    [Required, Range(0, 100000)] decimal? MonthlyCost,
    DateOnly? StartDate,
    DateOnly? EndDate,
    /// <summary>Iki kada galioja nuolaida (imtinai). <see cref="MonthlyCost"/> – kaina su nuolaida.</summary>
    DateOnly? DiscountEndDate,
    /// <summary>Kaina pasibaigus nuolaidai; nurodoma tik kartu su <see cref="DiscountEndDate"/>.</summary>
    [Range(0, 100000)] decimal? MonthlyCostAfterDiscount,
    /// <summary>Išankstinio nutraukimo mokestis, €.</summary>
    [Range(0, 100000)] decimal? TerminationFee,
    [StringLength(500)] string? TerminationTerms,
    [StringLength(2000)] string? Notes,
    /// <summary>TV / prenumeratos rūšis (tik kategorijoms Tv ir Subscription).</summary>
    SubscriptionKind? SubscriptionKind = null,
    BillingCycle? BillingCycle = null,
    UsageFrequency? Usage = null);
