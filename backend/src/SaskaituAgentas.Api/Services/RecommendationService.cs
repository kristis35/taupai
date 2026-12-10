using System.Text.Json;
using System.Text.Json.Serialization;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Repositories;

namespace SaskaituAgentas.Api.Services;

public interface IRecommendationService
{
    Task<ServiceResult<RecommendationResponse>> CreateAsync(
        Guid householdId, Guid contractId, Guid? userId, CreateRecommendationRequest request, CancellationToken ct = default);
    Task<ServiceResult<IReadOnlyList<RecommendationSummaryResponse>>> ListAsync(Guid householdId, Guid contractId, CancellationToken ct = default);
    Task<ServiceResult<RecommendationResponse>> GetAsync(Guid householdId, Guid contractId, Guid id, CancellationToken ct = default);
}

/// <summary>
/// Rekomendacijos (OFF-06): atrenka tinkamus katalogo pasiūlymus (<see cref="OfferEligibility"/>), apskaičiuoja jų
/// 12 mėn. kainą (<see cref="OfferCostCalculator"/>) ir išsaugo rezultatą kartu su skaičiavimo prielaidomis.
/// </summary>
public class RecommendationService(
    IOfferRepository offers,
    IContractRepository contracts,
    IHouseholdRepository households,
    TimeProvider clock) : IRecommendationService
{
    /// <summary>LEA nepriklausomų tiekėjų pasiūlymų apžvalgos prielaida – vidutinis būstas suvartoja apie 150 kWh per mėnesį.</summary>
    public const decimal DefaultMonthlyKwh = 150;

    private const int HistoryLimit = 20;

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly ContractCategory[] SupportedCategories =
        [ContractCategory.Electricity, ContractCategory.Mobile, ContractCategory.Internet];

    public async Task<ServiceResult<RecommendationResponse>> CreateAsync(
        Guid householdId, Guid contractId, Guid? userId, CreateRecommendationRequest request, CancellationToken ct = default)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        var contract = household is null ? null : await contracts.GetByIdAsync(householdId, contractId, ct);
        if (household is null || contract is null)
            return ServiceResult<RecommendationResponse>.Fail(ServiceError.NotFound, "Sutartis nerasta.");
        if (!SupportedCategories.Contains(contract.Category))
            return ServiceResult<RecommendationResponse>.Fail(ServiceError.Validation,
                "Pasiūlymų palyginimas kol kas galimas elektros, mobiliojo ryšio ir interneto sutartims.");

        var today = LocalCalendar.Today(clock);
        var nextMonth = FirstOfMonth(today).AddMonths(1);
        var switchDate = request.SwitchDate ?? nextMonth;
        if (switchDate < today)
            return ServiceResult<RecommendationResponse>.Fail(ServiceError.Validation, "Keitimo data negali būti praeityje.");
        if (switchDate > today.AddYears(2))
            return ServiceResult<RecommendationResponse>.Fail(ServiceError.Validation, "Keitimo data – ne vėliau kaip po 2 metų.");
        // Naujas planas paprastai įsigalioja nuo mėnesio pradžios.
        var periodStart = switchDate.Day == 1 ? switchDate : FirstOfMonth(switchDate).AddMonths(1);
        const int months = OfferCostCalculator.DefaultMonths;

        var electricity = contract.Category == ContractCategory.Electricity;
        var monthlyKwh = request.MonthlyKwh ?? DefaultMonthlyKwh;
        var needs = new EligibilityNeeds(
            monthlyKwh,
            contract.Category == ContractCategory.Mobile ? request.MinDataGb : null,
            contract.Category == ContractCategory.Mobile && request.RequireUnlimitedData,
            contract.Category == ContractCategory.Internet ? request.MinDownloadMbps : null,
            request.MaxContractTermMonths,
            electricity ? request.ElectricityPricing ?? [] : []);

        var current = OfferCostCalculator.CurrentCost(contract, periodStart, months);
        var feeApplies = OfferCostCalculator.TerminationFeeApplies(contract, switchDate);
        var switchingFee = feeApplies ? contract.TerminationFee!.Value : 0;

        var comparisons = new List<OfferComparison>();
        var excluded = new List<ExcludedOffer>();
        var extrapolatedAny = false;
        foreach (var plan in await offers.GetPlansAsync(contract.Category, null, activeOnly: true, ct))
        {
            var eligibility = OfferEligibility.Check(plan, contract, household, needs, today);
            if (!eligibility.IsEligible)
            {
                excluded.Add(new ExcludedOffer(plan.Id, plan.Provider?.Name ?? "", plan.Name, eligibility.Reasons));
                continue;
            }

            var cost = OfferCostCalculator.OfferCost(plan, periodStart, electricity ? monthlyKwh : 0, switchingFee, months);
            var warnings = eligibility.Warnings.ToList();
            if (cost.ExtrapolatedMonths.Count > 0)
            {
                extrapolatedAny = true;
                warnings.Add($"Kaina {cost.ExtrapolatedMonths.Count} mėn. dar nepaskelbta – laikoma nepakitusia.");
            }
            comparisons.Add(ToComparison(plan, cost, current.Total, warnings));
        }

        var ranked = comparisons.OrderBy(c => c.Cost.Total).ThenBy(c => c.ProviderName).ThenBy(c => c.PlanName).ToList();
        decimal? bestSavings = ranked.Count > 0 ? ranked[0].Savings : null;

        var criteria = request with { SwitchDate = switchDate };
        var assumptions = new CalculationAssumptions(
            today, switchDate, periodStart, months,
            electricity ? monthlyKwh : null,
            electricity ? (request.MonthlyKwh is null ? "default" : "user") : null,
            contract.MonthlyCost, contract.MonthlyCostAfterDiscount, contract.DiscountEndDate, contract.EndDate,
            feeApplies, switchingFee, PricesIncludeVat: true,
            BuildNotes(contract, electricity, request.MonthlyKwh is null, monthlyKwh, feeApplies, switchingFee, extrapolatedAny));
        var result = new RecommendationResult(current, ranked, excluded);

        var recommendation = new Recommendation
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            ContractId = contract.Id,
            CreatedByUserId = userId,
            Category = contract.Category,
            PeriodStart = periodStart,
            Months = months,
            CurrentCost = current.Total,
            BestSavings = bestSavings,
            EligibleCount = ranked.Count,
            CriteriaJson = JsonSerializer.Serialize(criteria, Json),
            AssumptionsJson = JsonSerializer.Serialize(assumptions, Json),
            ResultJson = JsonSerializer.Serialize(result, Json),
        };
        offers.AddRecommendation(recommendation);
        await offers.SaveChangesAsync(ct);

        recommendation.Contract = contract;
        return ServiceResult<RecommendationResponse>.Ok(ToResponse(recommendation));
    }

    public async Task<ServiceResult<IReadOnlyList<RecommendationSummaryResponse>>> ListAsync(
        Guid householdId, Guid contractId, CancellationToken ct = default)
    {
        if (await contracts.GetByIdAsync(householdId, contractId, ct) is null)
            return ServiceResult<IReadOnlyList<RecommendationSummaryResponse>>.Fail(ServiceError.NotFound, "Sutartis nerasta.");
        var list = await offers.GetRecommendationsAsync(householdId, contractId, HistoryLimit, ct);
        return ServiceResult<IReadOnlyList<RecommendationSummaryResponse>>.Ok(
            list.Select(RecommendationSummaryResponse.From).ToList());
    }

    public async Task<ServiceResult<RecommendationResponse>> GetAsync(
        Guid householdId, Guid contractId, Guid id, CancellationToken ct = default)
    {
        var recommendation = await offers.GetRecommendationAsync(householdId, id, ct);
        return recommendation is null || recommendation.ContractId != contractId
            ? ServiceResult<RecommendationResponse>.Fail(ServiceError.NotFound, "Palyginimas nerastas.")
            : ServiceResult<RecommendationResponse>.Ok(ToResponse(recommendation));
    }

    private static OfferComparison ToComparison(
        ServicePlan plan, OfferCostBreakdown cost, decimal currentTotal, IReadOnlyList<string> warnings)
    {
        var first = plan.PriceVersions.First(v => v.Id == cost.PriceVersionIds[0]);
        var savings = currentTotal - cost.Total;
        var percent = currentTotal > 0 ? Math.Round(savings / currentTotal * 100, 1) : 0;
        return new OfferComparison(
            plan.Id, plan.ProviderId, plan.Provider?.Name ?? "", plan.Name, plan.Description, plan.SourceUrl,
            first.SourceUrl, plan.PriceVersions.Where(v => cost.PriceVersionIds.Contains(v.Id)).Min(v => v.CheckedAt),
            plan.ContractTermMonths, plan.EarlyTerminationFee, plan.NewCustomersOnly, plan.ElectricityPricing,
            plan.PriceFixedMonths, plan.DataGb, plan.DataUnlimited, plan.MinutesUnlimited, plan.DownloadMbps,
            plan.InternetTechnology, plan.Notes, first.MonthlyFee, first.EnergyPricePerKwh, first.OneTimeFee,
            cost, savings, percent, warnings);
    }

    private static List<string> BuildNotes(
        Contract contract, bool electricity, bool defaultKwh, decimal monthlyKwh, bool feeApplies, decimal switchingFee,
        bool extrapolated)
    {
        var notes = new List<string>
        {
            "Visos kainos su PVM, kaip skelbia teikėjai; individualios nuolaidos ir papildomos paslaugos (įranga, draudimas) neįskaičiuotos.",
            "Dabartinės sutarties kaina imama iš sutarties duomenų; pasibaigus nuolaidai – kaina be nuolaidos. " +
            "Pasibaigus sutarties terminui laikoma, kad ji pratęsiama ta pačia kaina.",
        };
        if (electricity)
        {
            notes.Add(defaultKwh
                ? $"Suvartojimas – {monthlyKwh:0} kWh/mėn. (LEA vidutinio būsto prielaida), vienodas kiekvieną mėnesį."
                : $"Suvartojimas – {monthlyKwh:0.#} kWh/mėn. (nurodė vartotojas), vienodas kiekvieną mėnesį.");
            notes.Add("Elektros pasiūlymų kWh kaina – galutinė su persiuntimu (ESO) ir PVM, vienos laiko zonos. " +
                      "Dabartinė mėnesio suma lyginama tiesiogiai – jei ji atitinka kitokį suvartojimą, palyginimas netikslus.");
        }
        if (feeApplies)
            notes.Add($"Keičiant iki sutarties pabaigos ({contract.EndDate:yyyy-MM-dd}) pridėtas nutraukimo mokestis {switchingFee:0.00} € " +
                      "(visas, nors kai kurie teikėjai skaičiuoja proporcingai likusiam laikui).");
        else if (contract.TerminationFee is > 0)
            notes.Add(contract.EndDate is null
                ? "Sutartis neterminuota – laikoma, kad nutraukimo mokestis netaikomas."
                : "Keičiama pasibaigus sutarčiai – nutraukimo mokestis netaikomas.");
        if (extrapolated)
            notes.Add("Mėnesiams, kurių kaina dar nepaskelbta, imta paskutinė žinoma kaina.");
        return notes;
    }

    private static RecommendationResponse ToResponse(Recommendation r)
    {
        var criteria = JsonSerializer.Deserialize<CreateRecommendationRequest>(r.CriteriaJson, Json)!;
        var assumptions = JsonSerializer.Deserialize<CalculationAssumptions>(r.AssumptionsJson, Json)!;
        var result = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!;
        return new RecommendationResponse(
            r.Id, r.ContractId, r.Category, r.Contract?.ProviderName ?? "", r.Contract?.PlanName, r.CreatedAt, r.PeriodStart,
            r.Months, r.CurrentCost, r.BestSavings, r.EligibleCount, criteria, assumptions, result.Current, result.Offers,
            result.Excluded);
    }

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);
}
