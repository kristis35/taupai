using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public class ContractService(
    IContractRepository contracts,
    IHouseholdRepository households,
    IProviderRepository providers,
    TimeProvider clock) : IContractService
{
    private const string HouseholdNotFound = "Namų ūkis nerastas.";
    private const string ContractNotFound = "Sutartis nerasta.";

    // Sutarčių datos – Lietuvos kalendorinės dienos.
    private static readonly TimeZoneInfo LocalZone = FindLocalZone();

    public async Task<ServiceResult<IReadOnlyList<ContractResponse>>> GetByHouseholdAsync(
        Guid householdId, ContractCategory? category = null, string? search = null, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        if (household is null)
            return ServiceResult<IReadOnlyList<ContractResponse>>.Fail(ServiceError.NotFound, HouseholdNotFound);

        var today = Today();
        var list = (await contracts.GetByHouseholdAsync(householdId, category, search, ct))
            .Select(x => ContractResponse.From(x.Contract, x.DocumentCount, today, household.RenewalReminderDays))
            .ToList();
        return ServiceResult<IReadOnlyList<ContractResponse>>.Ok(list);
    }

    public async Task<ServiceResult<ExpenseSummaryResponse>> GetSummaryAsync(Guid householdId, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        if (household is null)
            return ServiceResult<ExpenseSummaryResponse>.Fail(ServiceError.NotFound, HouseholdNotFound);

        var today = Today();
        var list = (await contracts.GetByHouseholdAsync(householdId, ct: ct)).Select(x => x.Contract).ToList();
        var responses = list.Select(c => ContractResponse.From(c, 0, today, household.RenewalReminderDays)).ToList();

        var byCategory = responses
            .GroupBy(c => c.Category)
            .Select(g => new CategoryExpense(g.Key, g.Count(), g.Sum(c => c.CurrentMonthlyCost)))
            .OrderByDescending(x => x.MonthlyTotal)
            .ToList();

        // Prognozė: mėnesio kaina imama pagal pirmąją mėnesio dieną (einamajam – šiandien);
        // dar neprasidėjusios sutartys neskaičiuojamos. Pasibaigusios skaičiuojamos – dažniausiai jos pratęsiamos.
        var firstMonth = new DateOnly(today.Year, today.Month, 1);
        var months = Enumerable.Range(0, 12)
            .Select(i =>
            {
                var monthStart = firstMonth.AddMonths(i);
                var priceDay = i == 0 ? today : monthStart;
                var total = list
                    .Where(c => c.StartDate is not { } start || start <= monthStart.AddMonths(1).AddDays(-1))
                    .Sum(c => ContractPricing.MonthlyCostOn(c, priceDay));
                return new MonthExpense(monthStart, total);
            })
            .ToList();

        var horizon = today.AddYears(1);
        var priceChanges = list
            .Where(c => c.DiscountEndDate is { } end && end >= today && end < horizon)
            .OrderBy(c => c.DiscountEndDate)
            .Select(c => new UpcomingPriceChange(
                c.Id, c.Category, c.ProviderName, c.DiscountEndDate!.Value,
                c.DiscountEndDate.Value.DayNumber - today.DayNumber,
                ContractPricing.MonthlyCostOn(c, today), c.MonthlyCostAfterDiscount))
            .ToList();

        return ServiceResult<ExpenseSummaryResponse>.Ok(new ExpenseSummaryResponse(
            responses.Count,
            responses.Sum(c => c.CurrentMonthlyCost),
            list.Sum(c => c.MonthlyCostAfterDiscount ?? c.MonthlyCost),
            months.Sum(m => m.Total),
            responses.Count(c => c.Status == ContractStatus.ExpiringSoon),
            responses.Count(c => c.Status == ContractStatus.Expired),
            byCategory,
            months,
            priceChanges));
    }

    public async Task<ServiceResult<ContractDetailResponse>> GetDetailAsync(Guid householdId, Guid contractId, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        var contract = household is null ? null : await contracts.GetDetailAsync(householdId, contractId, ct);
        if (household is null || contract is null)
            return ServiceResult<ContractDetailResponse>.Fail(ServiceError.NotFound, ContractNotFound);

        return ServiceResult<ContractDetailResponse>.Ok(new ContractDetailResponse(
            ContractResponse.From(contract, contract.Documents.Count, Today(), household.RenewalReminderDays),
            contract.Provider is { } p ? ProviderResponse.From(p) : null,
            contract.Documents.Select(DocumentResponse.From).ToList()));
    }

    public async Task<ServiceResult<ContractResponse>> CreateAsync(Guid householdId, UpsertContractRequest request, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        if (household is null)
            return ServiceResult<ContractResponse>.Fail(ServiceError.NotFound, HouseholdNotFound);

        var contract = new Contract { Id = Guid.CreateVersion7(), HouseholdId = householdId, ProviderName = "" };
        if (await ApplyAsync(contract, request, ct) is { } error)
            return ServiceResult<ContractResponse>.Fail(ServiceError.Validation, error);

        await contracts.AddAsync(contract, ct);
        await contracts.SaveChangesAsync(ct);
        return ServiceResult<ContractResponse>.Ok(ContractResponse.From(contract, 0, Today(), household.RenewalReminderDays));
    }

    public async Task<ServiceResult<ContractResponse>> UpdateAsync(Guid householdId, Guid contractId, UpsertContractRequest request, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        var contract = household is null ? null : await contracts.GetByIdAsync(householdId, contractId, ct);
        if (household is null || contract is null)
            return ServiceResult<ContractResponse>.Fail(ServiceError.NotFound, ContractNotFound);

        if (await ApplyAsync(contract, request, ct) is { } error)
            return ServiceResult<ContractResponse>.Fail(ServiceError.Validation, error);

        await contracts.SaveChangesAsync(ct);
        var documentCount = await contracts.CountDocumentsAsync(contract.Id, ct);
        return ServiceResult<ContractResponse>.Ok(ContractResponse.From(contract, documentCount, Today(), household.RenewalReminderDays));
    }

    public async Task<bool> DeleteAsync(Guid householdId, Guid contractId, CancellationToken ct = default)
    {
        var contract = await contracts.GetByIdAsync(householdId, contractId, ct);
        if (contract is null) return false;

        contracts.Remove(contract);
        await contracts.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Validuoja užklausą ir perkelia ją į sutartį. Grąžina klaidos pranešimą arba null.</summary>
    private async Task<string?> ApplyAsync(Contract c, UpsertContractRequest r, CancellationToken ct)
    {
        var category = r.Category!.Value; // [Required] – patikrinta modelio validacijos
        if (r.StartDate is { } start && r.EndDate is { } end && end < start)
            return "Sutarties pabaigos data negali būti ankstesnė už pradžios datą.";
        if (r.StartDate is { } contractStart && r.DiscountEndDate is { } discountEnd && discountEnd < contractStart)
            return "Nuolaidos galiojimo pabaiga negali būti ankstesnė už sutarties pradžią.";
        if (r.MonthlyCostAfterDiscount is not null && r.DiscountEndDate is null)
            return "Nurodykite, iki kada galioja nuolaida.";

        string providerName;
        if (r.ProviderId is { } providerId)
        {
            var provider = await providers.GetByIdAsync(providerId, ct);
            // Neaktyvus teikėjas tinka tik jau su juo susietai sutarčiai.
            if (provider is null || (!provider.IsActive && c.ProviderId != providerId))
                return "Pasirinktas teikėjas nerastas.";
            if (!provider.Categories.Contains(category))
                return $"Teikėjas {provider.Name} šios paslaugos neteikia.";
            providerName = provider.Name;
        }
        else if (!string.IsNullOrWhiteSpace(r.ProviderName))
        {
            providerName = r.ProviderName.Trim();
        }
        else
        {
            return "Nurodykite teikėją.";
        }

        c.Category = category;
        c.ProviderId = r.ProviderId;
        c.ProviderName = providerName;
        c.PlanName = Clean(r.PlanName);
        c.ContractNumber = Clean(r.ContractNumber);
        c.MonthlyCost = r.MonthlyCost!.Value;
        c.StartDate = r.StartDate;
        c.EndDate = r.EndDate;
        c.DiscountEndDate = r.DiscountEndDate;
        c.MonthlyCostAfterDiscount = r.MonthlyCostAfterDiscount;
        c.TerminationFee = r.TerminationFee;
        c.TerminationTerms = Clean(r.TerminationTerms);
        c.Notes = Clean(r.Notes);
        c.SubscriptionKind = category is ContractCategory.Tv or ContractCategory.Subscription
            ? r.SubscriptionKind ?? (category == ContractCategory.Tv ? SubscriptionKind.TvPackage : c.SubscriptionKind)
            : null;
        if (r.BillingCycle is { } cycle) c.BillingCycle = cycle;
        if (r.Usage is { } usage) c.Usage = usage;
        return null;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private DateOnly Today() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), LocalZone).DateTime);

    private static TimeZoneInfo FindLocalZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Vilnius");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
