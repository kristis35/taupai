using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SaskaituAgentas.Api.Auth;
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

    // --- Administratoriaus rekomendacijos (ADM-04): juodraštis → taisymas → patvirtinimas ir išsiuntimas klientui ---
    Task<IReadOnlyList<AdminRecommendationListItem>> AdminListAsync(
        RecommendationStatus? status, RecommendationOrigin? origin, Guid? householdId, CancellationToken ct = default);
    Task<ServiceResult<AdminRecommendationResponse>> AdminGetAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<AdminRecommendationResponse>> AdminCreateDraftAsync(
        Guid adminUserId, AdminCreateRecommendationRequest request, CancellationToken ct = default);
    Task<ServiceResult<AdminRecommendationResponse>> AdminRecalculateAsync(
        Guid id, CreateRecommendationRequest criteria, CancellationToken ct = default);
    Task<ServiceResult<AdminRecommendationResponse>> AdminUpdateAsync(
        Guid id, AdminUpdateRecommendationRequest request, CancellationToken ct = default);
    Task<ServiceResult<AdminRecommendationResponse>> AdminSendAsync(Guid id, Guid adminUserId, CancellationToken ct = default);
    Task<ServiceResult<bool>> AdminDeleteDraftAsync(Guid id, CancellationToken ct = default);
}

/// <summary>
/// Rekomendacijos (OFF-06): atrenka tinkamus katalogo pasiūlymus (<see cref="OfferEligibility"/>), apskaičiuoja jų
/// 12 mėn. kainą (<see cref="OfferCostCalculator"/>) ir išsaugo rezultatą kartu su skaičiavimo prielaidomis.
/// </summary>
public class RecommendationService(
    IOfferRepository offers,
    IContractRepository contracts,
    IHouseholdRepository households,
    IUserRepository users,
    IEmailSender email,
    TimeProvider clock,
    ILogger<RecommendationService> logger) : IRecommendationService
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

    /// <summary>Palyginimo rezultatas, paruoštas įrašyti į <see cref="Recommendation"/>.</summary>
    private sealed record Computed(
        Contract Contract, DateOnly PeriodStart, int Months, decimal CurrentCost, decimal? BestSavings, int EligibleCount,
        string CriteriaJson, string AssumptionsJson, string ResultJson);

    private async Task<ServiceResult<Computed>> ComputeAsync(
        Guid householdId, Guid contractId, CreateRecommendationRequest request, CancellationToken ct)
    {
        var household = await households.GetByIdAsync(householdId, ct);
        var contract = household is null ? null : await contracts.GetByIdAsync(householdId, contractId, ct);
        if (household is null || contract is null)
            return ServiceResult<Computed>.Fail(ServiceError.NotFound, "Sutartis nerasta.");
        if (!SupportedCategories.Contains(contract.Category))
            return ServiceResult<Computed>.Fail(ServiceError.Validation,
                "Pasiūlymų palyginimas kol kas galimas elektros, mobiliojo ryšio ir interneto sutartims.");

        var today = LocalCalendar.Today(clock);
        var nextMonth = FirstOfMonth(today).AddMonths(1);
        var switchDate = request.SwitchDate ?? nextMonth;
        if (switchDate < today)
            return ServiceResult<Computed>.Fail(ServiceError.Validation, "Keitimo data negali būti praeityje.");
        if (switchDate > today.AddYears(2))
            return ServiceResult<Computed>.Fail(ServiceError.Validation, "Keitimo data – ne vėliau kaip po 2 metų.");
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

        return ServiceResult<Computed>.Ok(new Computed(
            contract, periodStart, months, current.Total, bestSavings, ranked.Count,
            JsonSerializer.Serialize(criteria, Json),
            JsonSerializer.Serialize(assumptions, Json),
            JsonSerializer.Serialize(result, Json)));
    }

    public async Task<ServiceResult<RecommendationResponse>> CreateAsync(
        Guid householdId, Guid contractId, Guid? userId, CreateRecommendationRequest request, CancellationToken ct = default)
    {
        var computed = await ComputeAsync(householdId, contractId, request, ct);
        if (!computed.IsSuccess) return ServiceResult<RecommendationResponse>.Fail(computed.Error, computed.Message!);
        var c = computed.Value!;
        var recommendation = new Recommendation
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            ContractId = c.Contract.Id,
            CreatedByUserId = userId,
            Category = c.Contract.Category,
            Origin = RecommendationOrigin.Customer,
            Status = RecommendationStatus.Sent,
            CriteriaJson = c.CriteriaJson,
            AssumptionsJson = c.AssumptionsJson,
            ResultJson = c.ResultJson,
        };
        Apply(recommendation, c);
        offers.AddRecommendation(recommendation);
        await offers.SaveChangesAsync(ct);

        recommendation.Contract = c.Contract;
        return ServiceResult<RecommendationResponse>.Ok(ToResponse(recommendation, forCustomer: true));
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
            : ServiceResult<RecommendationResponse>.Ok(ToResponse(recommendation, forCustomer: true));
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

    /// <summary>
    /// Klientui (<paramref name="forCustomer"/>) – be administratoriaus paslėptų pasiūlymų ir jų atmetimo priežasčių;
    /// administratoriui – visi pasiūlymai (paslėpti pažymimi <c>HiddenPlanIds</c>).
    /// </summary>
    private static RecommendationResponse ToResponse(Recommendation r, bool forCustomer)
    {
        var criteria = JsonSerializer.Deserialize<CreateRecommendationRequest>(r.CriteriaJson, Json)!;
        var assumptions = JsonSerializer.Deserialize<CalculationAssumptions>(r.AssumptionsJson, Json)!;
        var result = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!;
        var offerList = forCustomer ? result.Offers.Where(o => !r.HiddenPlanIds.Contains(o.PlanId)).ToList() : result.Offers;
        return new RecommendationResponse(
            r.Id, r.ContractId, r.Category, r.Contract?.ProviderName ?? "", r.Contract?.PlanName, r.CreatedAt, r.PeriodStart,
            r.Months, r.CurrentCost, r.BestSavings, r.EligibleCount, criteria, assumptions, result.Current, offerList,
            result.Excluded, r.Origin, r.Status, r.SentAt, r.AdminNote, r.RecommendedPlanId);
    }

    /// <summary>Įrašo apskaičiuotą rezultatą; geriausias sutaupymas ir skaičius – tik iš klientui matomų pasiūlymų.</summary>
    private static void Apply(Recommendation r, Computed c)
    {
        r.PeriodStart = c.PeriodStart;
        r.Months = c.Months;
        r.CurrentCost = c.CurrentCost;
        r.CriteriaJson = c.CriteriaJson;
        r.AssumptionsJson = c.AssumptionsJson;
        r.ResultJson = c.ResultJson;
        r.BestSavings = c.BestSavings;
        r.EligibleCount = c.EligibleCount;
    }

    private static void RefreshVisibleTotals(Recommendation r)
    {
        var result = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!;
        var visible = result.Offers.Where(o => !r.HiddenPlanIds.Contains(o.PlanId)).ToList();
        r.EligibleCount = visible.Count;
        r.BestSavings = visible.Count > 0 ? visible[0].Savings : null;
    }

    // --- Administratoriaus rekomendacijos (ADM-04) ---

    public async Task<IReadOnlyList<AdminRecommendationListItem>> AdminListAsync(
        RecommendationStatus? status, RecommendationOrigin? origin, Guid? householdId, CancellationToken ct = default)
    {
        var list = await offers.ListRecommendationsForAdminAsync(status, origin, householdId, 500, ct);
        return list.Select(r =>
        {
            string? recommendedName = null;
            if (r.RecommendedPlanId is { } planId)
            {
                var result = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!;
                recommendedName = result.Offers.FirstOrDefault(o => o.PlanId == planId) is { } o ? $"{o.ProviderName} – {o.PlanName}" : null;
            }
            return new AdminRecommendationListItem(
                r.Id, r.HouseholdId, r.Household?.Name ?? "", r.ContractId, r.Category, r.Contract?.ProviderName ?? "",
                r.Contract?.PlanName, r.Origin, r.Status, r.CreatedAt, r.SentAt, r.CurrentCost, r.BestSavings, r.EligibleCount,
                recommendedName);
        }).ToList();
    }

    public async Task<ServiceResult<AdminRecommendationResponse>> AdminGetAsync(Guid id, CancellationToken ct = default) =>
        await offers.GetRecommendationForAdminAsync(id, ct) is { } r
            ? ServiceResult<AdminRecommendationResponse>.Ok(await ToAdminResponseAsync(r, ct))
            : AdminNotFound();

    public async Task<ServiceResult<AdminRecommendationResponse>> AdminCreateDraftAsync(
        Guid adminUserId, AdminCreateRecommendationRequest request, CancellationToken ct = default)
    {
        var computed = await ComputeAsync(request.HouseholdId, request.ContractId, request.Criteria ?? EmptyCriteria, ct);
        if (!computed.IsSuccess) return ServiceResult<AdminRecommendationResponse>.Fail(computed.Error, computed.Message!);
        var c = computed.Value!;
        var recommendation = new Recommendation
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = request.HouseholdId,
            ContractId = c.Contract.Id,
            CreatedByUserId = adminUserId,
            Category = c.Contract.Category,
            Origin = RecommendationOrigin.Admin,
            Status = RecommendationStatus.Draft,
            CriteriaJson = c.CriteriaJson,
            AssumptionsJson = c.AssumptionsJson,
            ResultJson = c.ResultJson,
        };
        Apply(recommendation, c);
        offers.AddRecommendation(recommendation);
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Administratorius {AdminId} paruošė rekomendacijos juodraštį {RecommendationId} sutarčiai {ContractId}",
            adminUserId, recommendation.Id, c.Contract.Id);
        return await AdminGetAsync(recommendation.Id, ct);
    }

    public async Task<ServiceResult<AdminRecommendationResponse>> AdminRecalculateAsync(
        Guid id, CreateRecommendationRequest criteria, CancellationToken ct = default)
    {
        var r = await offers.GetRecommendationForAdminAsync(id, ct);
        if (r is null) return AdminNotFound();
        if (r.Status != RecommendationStatus.Draft) return NotDraft();

        var computed = await ComputeAsync(r.HouseholdId, r.ContractId, criteria, ct);
        if (!computed.IsSuccess) return ServiceResult<AdminRecommendationResponse>.Fail(computed.Error, computed.Message!);
        Apply(r, computed.Value!);
        // Pasirinkimai išlieka tik tiems pasiūlymams, kurie vis dar tinka.
        var planIds = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!.Offers.Select(o => o.PlanId).ToHashSet();
        r.HiddenPlanIds = r.HiddenPlanIds.Where(planIds.Contains).ToList();
        if (r.RecommendedPlanId is { } rec && !planIds.Contains(rec)) r.RecommendedPlanId = null;
        RefreshVisibleTotals(r);
        await offers.SaveChangesAsync(ct);
        return ServiceResult<AdminRecommendationResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<AdminRecommendationResponse>> AdminUpdateAsync(
        Guid id, AdminUpdateRecommendationRequest request, CancellationToken ct = default)
    {
        var r = await offers.GetRecommendationForAdminAsync(id, ct);
        if (r is null) return AdminNotFound();
        if (r.Status != RecommendationStatus.Draft) return NotDraft();

        var planIds = JsonSerializer.Deserialize<RecommendationResult>(r.ResultJson, Json)!.Offers.Select(o => o.PlanId).ToHashSet();
        var hidden = (request.HiddenPlanIds ?? []).Distinct().ToList();
        if (hidden.Any(h => !planIds.Contains(h)))
            return AdminInvalid("Slepiamo pasiūlymo šiame palyginime nėra.");
        if (request.RecommendedPlanId is { } recommended)
        {
            if (!planIds.Contains(recommended)) return AdminInvalid("Rekomenduojamo pasiūlymo šiame palyginime nėra.");
            if (hidden.Contains(recommended)) return AdminInvalid("Rekomenduojamas pasiūlymas negali būti paslėptas.");
        }

        r.HiddenPlanIds = hidden;
        r.RecommendedPlanId = request.RecommendedPlanId;
        r.AdminNote = string.IsNullOrWhiteSpace(request.AdminNote) ? null : request.AdminNote.Trim();
        RefreshVisibleTotals(r);
        await offers.SaveChangesAsync(ct);
        return ServiceResult<AdminRecommendationResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<AdminRecommendationResponse>> AdminSendAsync(Guid id, Guid adminUserId, CancellationToken ct = default)
    {
        var r = await offers.GetRecommendationForAdminAsync(id, ct);
        if (r is null) return AdminNotFound();
        if (r.Status != RecommendationStatus.Draft) return NotDraft();

        var assumptions = JsonSerializer.Deserialize<CalculationAssumptions>(r.AssumptionsJson, Json)!;
        var today = LocalCalendar.Today(clock);
        if (assumptions.CalculatedOn.AddDays(SwitchRequestService.SummaryValidityDays) < today || assumptions.SwitchDate < today)
            return ServiceResult<AdminRecommendationResponse>.Fail(ServiceError.Conflict,
                "Skaičiavimas pasenęs – kainos galėjo pasikeisti. Perskaičiuokite prieš siųsdami.");
        if (r.EligibleCount == 0 && r.AdminNote is null)
            return AdminInvalid("Klientui nebūtų rodomas nė vienas pasiūlymas – parašykite komentarą, kodėl.");

        r.Status = RecommendationStatus.Sent;
        r.SentAt = clock.GetUtcNow();
        r.ReviewedByUserId = adminUserId;
        await offers.SaveChangesAsync(ct);
        logger.LogInformation("Administratorius {AdminId} patvirtino ir išsiuntė rekomendaciją {RecommendationId}", adminUserId, r.Id);

        await NotifyCustomerAsync(r, ct);
        return ServiceResult<AdminRecommendationResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<bool>> AdminDeleteDraftAsync(Guid id, CancellationToken ct = default)
    {
        var r = await offers.GetRecommendationForAdminAsync(id, ct);
        if (r is null) return ServiceResult<bool>.Fail(ServiceError.NotFound, "Rekomendacija nerasta.");
        if (r.Status != RecommendationStatus.Draft)
            return ServiceResult<bool>.Fail(ServiceError.Conflict, "Išsiųstos rekomendacijos ištrinti negalima.");
        offers.RemoveRecommendation(r);
        await offers.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    private async Task NotifyCustomerAsync(Recommendation r, CancellationToken ct)
    {
        var members = await users.ListByHouseholdAsync(r.HouseholdId, ct);
        var contract = r.Contract;
        var contractName = contract is null ? "" : contract.PlanName is { } plan ? $"„{contract.ProviderName}“ ({plan})" : $"„{contract.ProviderName}“";
        foreach (var owner in members.Where(m => m.HouseholdRole == HouseholdRole.Owner))
        {
            var body = new StringBuilder()
                .AppendLine($"Sveiki, {owner.FullName},")
                .AppendLine()
                .AppendLine($"peržiūrėjome jūsų sutartį {contractName} ir paruošėme pasiūlymų palyginimą.");
            if (r.BestSavings is > 0)
                body.AppendLine($"Galimas sutaupymas – iki {r.BestSavings:0.00} € per {r.Months} mėn.");
            if (r.AdminNote is { } note)
                body.AppendLine().AppendLine($"Komentaras: {note}");
            body.AppendLine().AppendLine("Prisijunkite ir atsidarykite sutartį → „Pigesni pasiūlymai“.");
            await email.SendAsync(owner.Email, "Paruošėme jums pigesnių pasiūlymų – SąskaitųAgentas.lt", body.ToString(), ct);
        }
    }

    private async Task<AdminRecommendationResponse> ToAdminResponseAsync(Recommendation r, CancellationToken ct)
    {
        var createdBy = r.CreatedByUserId is { } c ? await users.GetByIdAsync(c, ct) : null;
        var reviewedBy = r.ReviewedByUserId is { } v ? await users.GetByIdAsync(v, ct) : null;
        var assumptions = JsonSerializer.Deserialize<CalculationAssumptions>(r.AssumptionsJson, Json)!;
        var validUntil = assumptions.CalculatedOn.AddDays(SwitchRequestService.SummaryValidityDays);
        if (assumptions.SwitchDate < validUntil) validUntil = assumptions.SwitchDate;
        return new AdminRecommendationResponse(
            ToResponse(r, forCustomer: false), r.HouseholdId, r.Household?.Name ?? "",
            r.Contract is null ? null : ContractResponse.From(
                r.Contract, 0, LocalCalendar.Today(clock), r.Household?.RenewalReminderDays ?? Household.DefaultRenewalReminderDays),
            r.HiddenPlanIds,
            createdBy?.FullName, reviewedBy?.FullName, validUntil, r.Status == RecommendationStatus.Draft);
    }

    private static readonly CreateRecommendationRequest EmptyCriteria = new(null, null, false, null, null, null, null);

    private static ServiceResult<AdminRecommendationResponse> AdminNotFound() =>
        ServiceResult<AdminRecommendationResponse>.Fail(ServiceError.NotFound, "Rekomendacija nerasta.");
    private static ServiceResult<AdminRecommendationResponse> NotDraft() =>
        ServiceResult<AdminRecommendationResponse>.Fail(ServiceError.Conflict, "Rekomendacija jau išsiųsta klientui – jos keisti negalima.");
    private static ServiceResult<AdminRecommendationResponse> AdminInvalid(string message) =>
        ServiceResult<AdminRecommendationResponse>.Fail(ServiceError.Validation, message);

    private static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);
}
