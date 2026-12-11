using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Repositories;
using SaskaituAgentas.Api.Switching;

namespace SaskaituAgentas.Api.Services;

/// <summary>Iš kur klientas davė sutikimą (registruojama kartu su sutikimu).</summary>
public record ClientInfo(string? IpAddress, string? UserAgent);

public interface ISwitchRequestService
{
    Task<ServiceResult<SwitchSummary>> PreviewAsync(Guid householdId, SwitchPreviewRequest request, CancellationToken ct = default);
    Task<ServiceResult<SwitchRequestResponse>> CreateAsync(
        Guid householdId, Guid userId, CreateSwitchRequest request, ClientInfo client, CancellationToken ct = default);
    Task<IReadOnlyList<SwitchRequestListItem>> ListAsync(Guid householdId, Guid? contractId, CancellationToken ct = default);
    Task<ServiceResult<SwitchRequestResponse>> GetAsync(Guid householdId, Guid id, CancellationToken ct = default);
    Task<ServiceResult<SwitchRequestResponse>> CancelAsync(
        Guid householdId, Guid id, Guid userId, CancelSwitchRequest request, CancellationToken ct = default);
    Task<ServiceResult<SwitchRequestResponse>> ReplyAsync(
        Guid householdId, Guid id, Guid userId, SwitchReplyRequest request, CancellationToken ct = default);

    Task<IReadOnlyList<SwitchRequestListItem>> AdminListAsync(SwitchRequestStatus? status, CancellationToken ct = default);
    Task<ServiceResult<AdminSwitchRequestResponse>> AdminGetAsync(Guid id, CancellationToken ct = default);
    Task<ServiceResult<AdminSwitchRequestResponse>> AdminChangeStatusAsync(
        Guid id, Guid adminUserId, AdminSwitchStatusRequest request, CancellationToken ct = default);

    /// <summary>Vidinė pastaba (klientas nemato).</summary>
    Task<ServiceResult<AdminSwitchRequestResponse>> AdminAddNoteAsync(
        Guid id, Guid adminUserId, AdminSwitchNoteRequest request, CancellationToken ct = default);

    /// <summary>Faktinis sutaupymas ir paslaugos mokestis užbaigtai užklausai (ADM-06).</summary>
    Task<ServiceResult<AdminSwitchRequestResponse>> AdminRecordOutcomeAsync(
        Guid id, Guid adminUserId, AdminSwitchOutcomeRequest request, CancellationToken ct = default);
}

/// <summary>
/// „Sutvarkyk už mane“ (SW-02..SW-05): suvestinė iš išsaugoto palyginimo, patikrinta pagal dabartinį katalogą ir sutartį;
/// patvirtinus – užklausa su atskirai užregistruotais sutikimais ir būsenų eiga.
/// </summary>
public class SwitchRequestService(
    ISwitchRequestRepository requests,
    IOfferRepository offers,
    IContractRepository contracts,
    IUserRepository users,
    TimeProvider clock,
    ILogger<SwitchRequestService> logger) : ISwitchRequestService
{
    /// <summary>Kiek dienų palyginimo rezultatą galima naudoti keitimui (kainos keičiasi).</summary>
    public const int SummaryValidityDays = 7;

    private static readonly JsonSerializerOptions Json = RecommendationService.Json;

    public async Task<ServiceResult<SwitchSummary>> PreviewAsync(
        Guid householdId, SwitchPreviewRequest request, CancellationToken ct = default)
    {
        var built = await BuildSummaryAsync(householdId, request.RecommendationId, request.PlanId, ct);
        return built.IsSuccess
            ? ServiceResult<SwitchSummary>.Ok(built.Value!.Summary)
            : ServiceResult<SwitchSummary>.Fail(built.Error, built.Message!);
    }

    public async Task<ServiceResult<SwitchRequestResponse>> CreateAsync(
        Guid householdId, Guid userId, CreateSwitchRequest request, ClientInfo client, CancellationToken ct = default)
    {
        if (!request.SummaryConfirmed)
            return Invalid("Patvirtinkite, kad susipažinote su kaina, mokesčiais ir sąlygomis.");
        if (request.ConsentVersion != ConsentTexts.Version)
            return ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Conflict,
                "Sutikimų tekstai atnaujinti – perskaitykite juos iš naujo.");
        var missing = ConsentTexts.Required.Where(t => !request.Consents.Contains(t)).ToList();
        if (missing.Count > 0)
            return Invalid("Pažymėkite visus sutikimus: " + string.Join(", ", missing.Select(ConsentTexts.Title)) + ".");

        var built = await BuildSummaryAsync(householdId, request.RecommendationId, request.PlanId, ct);
        if (!built.IsSuccess) return ServiceResult<SwitchRequestResponse>.Fail(built.Error, built.Message!);
        var (summary, contract) = built.Value!;

        if (await requests.HasOpenForContractAsync(contract.Id, ct))
            return OpenExists();
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || user.HouseholdId != householdId)
            return ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Unauthorized, "Vartotojas nerastas.");

        var now = clock.GetUtcNow();
        var switchRequest = new SwitchRequest
        {
            Id = Guid.CreateVersion7(),
            HouseholdId = householdId,
            ContractId = contract.Id,
            RecommendationId = summary.RecommendationId,
            ServicePlanId = summary.PlanId,
            CreatedByUserId = userId,
            Status = SwitchRequestStatus.New,
            Category = summary.Category,
            CurrentProviderName = summary.CurrentProviderName,
            CurrentPlanName = summary.CurrentPlanName,
            NewProviderName = summary.NewProviderName,
            NewPlanName = summary.NewPlanName,
            SwitchDate = summary.SwitchDate,
            PeriodStart = summary.PeriodStart,
            Months = summary.Months,
            CurrentCost = summary.CurrentCost,
            NewCost = summary.NewCost,
            Savings = summary.Savings,
            OneTimeFees = summary.OneTimeFeesTotal,
            SummaryJson = JsonSerializer.Serialize(summary, Json),
            SummaryConfirmedAt = now,
            ContactPhone = Clean(request.ContactPhone),
            CustomerNote = Clean(request.Note),
        };
        switchRequest.StatusChanges.Add(new SwitchRequestStatusChange
        {
            Id = Guid.CreateVersion7(),
            ToStatus = SwitchRequestStatus.New,
            Note = switchRequest.CustomerNote,
            Actor = SwitchRequestActor.Customer,
            ChangedByUserId = userId,
        });
        // Kiekvienas sutikimas – atskiras įrašas su tiksliu parodytu tekstu (SW-04).
        foreach (var consent in summary.Consents)
        {
            switchRequest.Authorizations.Add(new CustomerAuthorization
            {
                Id = Guid.CreateVersion7(),
                HouseholdId = householdId,
                Type = consent.Type,
                TextVersion = ConsentTexts.Version,
                Text = consent.Text,
                UserId = userId,
                GrantedByName = user.FullName,
                GrantedByEmail = user.Email,
                GrantedAt = now,
                IpAddress = Truncate(client.IpAddress, 64),
                UserAgent = Truncate(client.UserAgent, 512),
            });
        }
        requests.Add(switchRequest);

        try
        {
            await requests.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return OpenExists();
        }
        logger.LogInformation("Sukurta keitimo užklausa {RequestId} sutarčiai {ContractId}", switchRequest.Id, contract.Id);
        return ServiceResult<SwitchRequestResponse>.Ok(ToResponse(switchRequest, admin: false));
    }

    public async Task<IReadOnlyList<SwitchRequestListItem>> ListAsync(Guid householdId, Guid? contractId, CancellationToken ct = default) =>
        (await requests.ListByHouseholdAsync(householdId, contractId, ct)).Select(r => ToListItem(r, null)).ToList();

    public async Task<ServiceResult<SwitchRequestResponse>> GetAsync(Guid householdId, Guid id, CancellationToken ct = default) =>
        await requests.GetAsync(householdId, id, ct) is { } r
            ? ServiceResult<SwitchRequestResponse>.Ok(ToResponse(r, admin: false))
            : NotFound();

    public async Task<ServiceResult<SwitchRequestResponse>> CancelAsync(
        Guid householdId, Guid id, Guid userId, CancelSwitchRequest request, CancellationToken ct = default)
    {
        var r = await requests.GetAsync(householdId, id, ct);
        if (r is null) return NotFound();
        if (!SwitchWorkflow.CustomerCanCancel(r.Status))
            return ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Conflict, r.Status == SwitchRequestStatus.InProgress
                ? "Keitimas jau vykdomas pas teikėjus – atšaukti galima tik susisiekus su mumis."
                : "Užbaigtos ar atšauktos užklausos atšaukti negalima.");

        var reason = Clean(request.Reason);
        Move(r, SwitchRequestStatus.Cancelled, reason, SwitchRequestActor.Customer, userId);
        Revoke(r, userId, reason ?? "Klientas atšaukė užklausą.");
        await requests.SaveChangesAsync(ct);
        return ServiceResult<SwitchRequestResponse>.Ok(ToResponse(r, admin: false));
    }

    public async Task<ServiceResult<SwitchRequestResponse>> ReplyAsync(
        Guid householdId, Guid id, Guid userId, SwitchReplyRequest request, CancellationToken ct = default)
    {
        var r = await requests.GetAsync(householdId, id, ct);
        if (r is null) return NotFound();
        if (!SwitchWorkflow.CustomerCanReply(r.Status))
            return ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Conflict, "Užklausa nelaukia jūsų atsakymo.");
        var message = Clean(request.Message);
        if (message is null) return Invalid("Įrašykite atsakymą.");

        Move(r, SwitchRequestStatus.Reviewing, message, SwitchRequestActor.Customer, userId);
        await requests.SaveChangesAsync(ct);
        return ServiceResult<SwitchRequestResponse>.Ok(ToResponse(r, admin: false));
    }

    public async Task<IReadOnlyList<SwitchRequestListItem>> AdminListAsync(SwitchRequestStatus? status, CancellationToken ct = default) =>
        (await requests.ListAllAsync(status, ct)).Select(r => ToListItem(r, r.Household?.Name ?? "")).ToList();

    public async Task<ServiceResult<AdminSwitchRequestResponse>> AdminGetAsync(Guid id, CancellationToken ct = default)
    {
        var r = await requests.GetForAdminAsync(id, ct);
        return r is null
            ? ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.NotFound, "Užklausa nerasta.")
            : ServiceResult<AdminSwitchRequestResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<AdminSwitchRequestResponse>> AdminChangeStatusAsync(
        Guid id, Guid adminUserId, AdminSwitchStatusRequest request, CancellationToken ct = default)
    {
        var r = await requests.GetForAdminAsync(id, ct);
        if (r is null) return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.NotFound, "Užklausa nerasta.");
        if (!SwitchWorkflow.AdminCanMove(r.Status, request.Status))
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Conflict,
                $"Iš būsenos {r.Status} negalima pereiti į {request.Status}.");
        var note = Clean(request.Note);
        if (note is null && SwitchWorkflow.NoteRequired(request.Status))
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Validation,
                "Parašykite klientui, ko laukiama arba kodėl užklausa atšaukiama.");

        Move(r, request.Status, note, SwitchRequestActor.Admin, adminUserId);
        if (request.Status == SwitchRequestStatus.Cancelled)
            Revoke(r, adminUserId, note!);
        await requests.SaveChangesAsync(ct);
        return ServiceResult<AdminSwitchRequestResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<AdminSwitchRequestResponse>> AdminAddNoteAsync(
        Guid id, Guid adminUserId, AdminSwitchNoteRequest request, CancellationToken ct = default)
    {
        var r = await requests.GetForAdminAsync(id, ct);
        if (r is null) return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.NotFound, "Užklausa nerasta.");
        var text = Clean(request.Text);
        if (text is null) return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Validation, "Įrašykite pastabą.");

        await AddNoteAsync(r, adminUserId, text, ct);
        await requests.SaveChangesAsync(ct);
        return ServiceResult<AdminSwitchRequestResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    public async Task<ServiceResult<AdminSwitchRequestResponse>> AdminRecordOutcomeAsync(
        Guid id, Guid adminUserId, AdminSwitchOutcomeRequest request, CancellationToken ct = default)
    {
        var r = await requests.GetForAdminAsync(id, ct);
        if (r is null) return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.NotFound, "Užklausa nerasta.");
        if (r.Status != SwitchRequestStatus.Completed)
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Conflict,
                "Faktinį sutaupymą ir paslaugos mokestį galima registruoti tik užbaigtai užklausai.");
        if (request.ActualSavings is null != request.ActualSavingsMonths is null)
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Validation,
                "Nurodykite faktinį sutaupymą kartu su laikotarpiu (mėn.).");
        if (request.ServiceFee is null && request.ServiceFeePaidOn is not null)
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Validation,
                "Apmokėjimo data nurodoma tik kartu su paslaugos mokesčiu.");
        if (request.ServiceFeePaidOn is { } paid && paid > LocalCalendar.Today(clock))
            return ServiceResult<AdminSwitchRequestResponse>.Fail(ServiceError.Validation, "Apmokėjimo data negali būti ateityje.");

        var now = clock.GetUtcNow();
        var changes = new List<string>();
        var savingsNote = Clean(request.ActualSavingsNote);
        if (r.ActualSavings != request.ActualSavings || r.ActualSavingsMonths != request.ActualSavingsMonths
            || r.ActualSavingsNote != savingsNote)
        {
            r.ActualSavings = request.ActualSavings;
            r.ActualSavingsMonths = request.ActualSavingsMonths;
            r.ActualSavingsNote = savingsNote;
            r.ActualSavingsRecordedAt = request.ActualSavings is null ? null : now;
            r.ActualSavingsRecordedByUserId = request.ActualSavings is null ? null : adminUserId;
            changes.Add(request.ActualSavings is { } s
                ? $"Faktinis sutaupymas: {s:0.00} € per {request.ActualSavingsMonths} mėn."
                : "Faktinis sutaupymas pašalintas.");
        }

        var feeNote = Clean(request.ServiceFeeNote);
        if (r.ServiceFee != request.ServiceFee || r.ServiceFeeNote != feeNote || r.ServiceFeePaidOn != request.ServiceFeePaidOn)
        {
            r.ServiceFee = request.ServiceFee;
            r.ServiceFeeNote = feeNote;
            r.ServiceFeePaidOn = request.ServiceFeePaidOn;
            r.ServiceFeeRecordedAt = request.ServiceFee is null ? null : now;
            r.ServiceFeeRecordedByUserId = request.ServiceFee is null ? null : adminUserId;
            changes.Add(request.ServiceFee is { } fee
                ? $"Paslaugos mokestis: {fee:0.00} €" + (request.ServiceFeePaidOn is { } p ? $", apmokėta {p:yyyy-MM-dd}." : ", neapmokėta.")
                : "Paslaugos mokestis pašalintas.");
        }

        if (changes.Count > 0)
        {
            // Pakeitimų istorija – vidinėse pastabose.
            await AddNoteAsync(r, adminUserId, string.Join(" ", changes), ct);
            await requests.SaveChangesAsync(ct);
            logger.LogInformation("Administratorius {AdminId} užregistravo keitimo užklausos {RequestId} rezultatą", adminUserId, r.Id);
        }
        return ServiceResult<AdminSwitchRequestResponse>.Ok(await ToAdminResponseAsync(r, ct));
    }

    private async Task AddNoteAsync(SwitchRequest r, Guid adminUserId, string text, CancellationToken ct)
    {
        var author = await users.GetByIdAsync(adminUserId, ct);
        // Be Id: EF sugeneruoja raktą ir naują įrašą (rastą per navigaciją) prideda, o ne bando atnaujinti.
        r.Notes.Add(new SwitchRequestNote
        {
            SwitchRequestId = r.Id,
            AuthorUserId = adminUserId,
            AuthorName = author?.FullName ?? "Administratorius",
            Text = text,
        });
    }

    // --- Suvestinė (SW-03) ---

    private record BuiltSummary(SwitchSummary Summary, Contract Contract);

    private async Task<ServiceResult<BuiltSummary>> BuildSummaryAsync(
        Guid householdId, Guid recommendationId, Guid planId, CancellationToken ct)
    {
        var recommendation = await offers.GetRecommendationAsync(householdId, recommendationId, ct);
        if (recommendation is null) return Fail(ServiceError.NotFound, "Palyginimas nerastas.");
        var contract = await contracts.GetByIdAsync(householdId, recommendation.ContractId, ct);
        if (contract is null) return Fail(ServiceError.NotFound, "Sutartis nerasta.");

        var assumptions = JsonSerializer.Deserialize<CalculationAssumptions>(recommendation.AssumptionsJson, Json)!;
        var result = JsonSerializer.Deserialize<RecommendationResult>(recommendation.ResultJson, Json)!;
        var offer = recommendation.HiddenPlanIds.Contains(planId) ? null : result.Offers.FirstOrDefault(o => o.PlanId == planId);
        if (offer is null) return Fail(ServiceError.NotFound, "Šio pasiūlymo palyginime nėra.");

        var today = LocalCalendar.Today(clock);
        const string recalc = " Palyginkite pasiūlymus iš naujo.";
        if (assumptions.CalculatedOn.AddDays(SummaryValidityDays) < today)
            return Fail(ServiceError.Conflict, $"Palyginimas senesnis nei {SummaryValidityDays} d. – kainos galėjo pasikeisti." + recalc);
        if (assumptions.SwitchDate < today)
            return Fail(ServiceError.Conflict, "Palyginimo keitimo data jau praėjo." + recalc);

        var plan = await offers.GetPlanAsync(planId, ct);
        if (plan is null || !plan.IsActive || plan.Provider is not { IsActive: true }
            || plan.AvailableUntil is { } until && until < today)
            return Fail(ServiceError.Conflict, "Šis pasiūlymas nebegalioja." + recalc);

        // Suvestinė turi sutapti su tuo, ką rodo dabartinis katalogas ir sutartis – kitaip klientas patvirtintų pasenusią kainą.
        var current = OfferCostCalculator.CurrentCost(contract, assumptions.PeriodStart, assumptions.Months);
        var feeApplies = OfferCostCalculator.TerminationFeeApplies(contract, assumptions.SwitchDate);
        var switchingFee = feeApplies ? contract.TerminationFee!.Value : 0;
        if (current.Total != recommendation.CurrentCost || switchingFee != assumptions.SwitchingFee)
            return Fail(ServiceError.Conflict, "Sutarties duomenys pasikeitė po palyginimo." + recalc);
        var cost = OfferCostCalculator.OfferCost(plan, assumptions.PeriodStart, assumptions.MonthlyKwh ?? 0, switchingFee, assumptions.Months);
        if (cost.Total != offer.Cost.Total)
            return Fail(ServiceError.Conflict, "Pasiūlymo kaina pasikeitė po palyginimo." + recalc);

        var fees = new List<SwitchFee>();
        if (cost.OneTimeFees > 0)
            fees.Add(new SwitchFee("Vienkartinis naujo plano mokestis (aktyvacija, pajungimas)", cost.OneTimeFees, true, null));
        if (switchingFee > 0)
            fees.Add(new SwitchFee("Dabartinės sutarties išankstinio nutraukimo mokestis", switchingFee, true,
                $"Keičiant iki sutarties pabaigos ({contract.EndDate:yyyy-MM-dd})."));
        if (plan.EarlyTerminationFee is > 0)
            fees.Add(new SwitchFee("Naujo plano išankstinio nutraukimo mokestis", plan.EarlyTerminationFee.Value, false,
                "Mokamas tik nutraukus naują sutartį anksčiau laiko."));

        var monthly = assumptions.MonthlyKwh;
        var savingsPercent = current.Total > 0 ? Math.Round((current.Total - cost.Total) / current.Total * 100, 1) : 0;
        var validUntil = assumptions.CalculatedOn.AddDays(SummaryValidityDays);
        if (plan.AvailableUntil is { } availableUntil && availableUntil < validUntil) validUntil = availableUntil;
        if (assumptions.SwitchDate < validUntil) validUntil = assumptions.SwitchDate;

        var summary = new SwitchSummary(
            recommendation.Id, plan.Id, contract.Id, contract.Category,
            contract.ProviderName, contract.PlanName, contract.ContractNumber,
            plan.Provider!.Name, plan.Name, plan.SourceUrl, offer.PriceCheckedAt,
            assumptions.SwitchDate, assumptions.PeriodStart, assumptions.Months,
            offer.MonthlyFee, offer.EnergyPricePerKwh, monthly,
            cost.Months[0].Amount - cost.OneTimeFees - cost.SwitchingFee, cost.Total, current.Total, current.Total - cost.Total, savingsPercent,
            fees, cost.OneTimeFees + cost.SwitchingFee,
            BuildTerms(plan, contract, cost, assumptions),
            BuildWarnings(offer, contract, current.Total - cost.Total),
            recommendation.CreatedAt, validUntil,
            ConsentTexts.Version,
            ConsentTexts.Required
                .Select(t => new SwitchConsent(t, ConsentTexts.Title(t),
                    ConsentTexts.Text(t, contract.ProviderName, plan.Provider!.Name, plan.Name)))
                .ToList());
        return ServiceResult<BuiltSummary>.Ok(new BuiltSummary(summary, contract));

        static ServiceResult<BuiltSummary> Fail(ServiceError error, string message) => ServiceResult<BuiltSummary>.Fail(error, message);
    }

    private static List<string> BuildTerms(
        ServicePlan plan, Contract contract, OfferCostBreakdown cost, CalculationAssumptions assumptions)
    {
        var terms = new List<string>
        {
            assumptions.SwitchDate == assumptions.PeriodStart
                ? $"Naujas planas galiotų nuo {assumptions.PeriodStart:yyyy-MM-dd}."
                : $"Pageidaujama keitimo data {assumptions.SwitchDate:yyyy-MM-dd}; naujas planas galiotų nuo {assumptions.PeriodStart:yyyy-MM-dd}.",
            plan.ContractTermMonths switch
            {
                null => "Įsipareigojimo terminas nežinomas – patikslinsime pas teikėją prieš užsakydami.",
                0 => "Be įsipareigojimo – naują sutartį galėsite nutraukti bet kada.",
                var m => $"Įsipareigojimas {m} mėn.",
            },
        };
        switch (plan.ElectricityPricing)
        {
            case ElectricityPricing.Fixed when plan.PriceFixedMonths is { } fixedMonths:
                terms.Add($"kWh kaina fiksuota {fixedMonths} mėn.");
                break;
            case ElectricityPricing.Exchange:
                terms.Add("kWh kaina kinta pagal „Nord Pool“ biržą – faktinė suma gali skirtis nuo apskaičiuotos.");
                break;
            case ElectricityPricing.Regulated:
                terms.Add("Visuomeninio tiekimo kainą kas pusmetį tvirtina VERT.");
                break;
        }
        if (cost.Discounts > 0)
            terms.Add($"Įskaičiuota {cost.Discounts:0.00} € nuolaida; jai pasibaigus mėnesio mokestis didesnis.");
        if (plan.NewCustomersOnly)
            terms.Add("Pasiūlymas taikomas tik naujiems teikėjo klientams.");
        if (plan.RequiresAvailabilityCheck)
            terms.Add("Teikėjas turi patvirtinti, kad paslaugą galima įvesti jūsų adresu.");
        if (contract.EndDate is { } end)
            terms.Add($"Dabartinė sutartis su „{contract.ProviderName}“ galioja iki {end:yyyy-MM-dd}.");
        if (!string.IsNullOrWhiteSpace(contract.TerminationTerms))
            terms.Add($"Dabartinės sutarties nutraukimo sąlygos: {contract.TerminationTerms.Trim()}");
        terms.Add("Kainos su PVM. Galutines sąlygas patvirtina teikėjas – jei jos skirsis nuo šios suvestinės, prieš tęsdami jūsų paklausime.");
        return terms;
    }

    private static List<string> BuildWarnings(OfferComparison offer, Contract contract, decimal savings)
    {
        var warnings = offer.Warnings.ToList();
        if (savings <= 0)
            warnings.Insert(0, "Šis pasiūlymas per laikotarpį nepigesnis už dabartinę sutartį.");
        if (string.IsNullOrWhiteSpace(contract.ContractNumber))
            warnings.Add("Sutarties numeris nenurodytas – jo gali prireikti nutraukiant dabartinę sutartį.");
        return warnings;
    }

    // --- Pagalbinės ---

    private void Move(SwitchRequest r, SwitchRequestStatus to, string? note, SwitchRequestActor actor, Guid userId)
    {
        // Be Id: EF sugeneruoja raktą ir naują įrašą (rastą per navigaciją) prideda, o ne bando atnaujinti.
        r.StatusChanges.Add(new SwitchRequestStatusChange
        {
            SwitchRequestId = r.Id,
            FromStatus = r.Status,
            ToStatus = to,
            Note = note,
            Actor = actor,
            ChangedByUserId = userId,
        });
        r.Status = to;
        var now = clock.GetUtcNow();
        if (to == SwitchRequestStatus.Completed) r.CompletedAt = now;
        if (to == SwitchRequestStatus.Cancelled) r.CancelledAt = now;
    }

    /// <summary>Atšaukus užklausą jos sutikimai nebegalioja (įrašai lieka istorijai).</summary>
    private void Revoke(SwitchRequest r, Guid userId, string reason)
    {
        var now = clock.GetUtcNow();
        foreach (var a in r.Authorizations.Where(a => a.RevokedAt is null))
        {
            a.RevokedAt = now;
            a.RevokedByUserId = userId;
            a.RevocationReason = Truncate(reason, 1000);
        }
    }

    private async Task<AdminSwitchRequestResponse> ToAdminResponseAsync(SwitchRequest r, CancellationToken ct)
    {
        var creator = r.CreatedByUserId is { } uid ? await users.GetByIdAsync(uid, ct) : null;
        return new AdminSwitchRequestResponse(
            ToResponse(r, admin: true), r.HouseholdId, r.Household?.Name ?? "", r.Household?.City,
            creator?.FullName, creator?.Email, SwitchWorkflow.NextForAdmin(r.Status),
            r.Notes.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
                .Select(n => new SwitchNoteResponse(n.Id, n.AuthorName, n.Text, n.CreatedAt)).ToList(),
            new SwitchOutcomeResponse(
                r.Savings, r.Months,
                r.ActualSavings, r.ActualSavingsMonths,
                r.ActualSavings is { } s && r.ActualSavingsMonths is { } m and > 0 ? Math.Round(s / m * 12, 2) : null,
                r.ActualSavingsNote, r.ActualSavingsRecordedAt,
                r.ServiceFee, r.ServiceFeeNote, r.ServiceFeePaidOn, r.ServiceFeeRecordedAt,
                r.Status == SwitchRequestStatus.Completed));
    }

    private static SwitchRequestResponse ToResponse(SwitchRequest r, bool admin) => new(
        r.Id, r.ContractId, r.ServicePlanId, r.Status, r.ContactPhone, r.CustomerNote, r.CreatedAt, r.UpdatedAt,
        r.SummaryConfirmedAt, r.CompletedAt, r.CancelledAt,
        JsonSerializer.Deserialize<SwitchSummary>(r.SummaryJson, Json)!,
        r.StatusChanges.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id).Select(SwitchStatusChangeResponse.From).ToList(),
        r.Authorizations.OrderBy(a => a.Type).Select(a => new CustomerAuthorizationResponse(
            a.Id, a.Type, ConsentTexts.Title(a.Type), a.TextVersion, a.Text, a.GrantedByName, a.GrantedAt, a.RevokedAt,
            a.RevocationReason, admin ? a.GrantedByEmail : null, admin ? a.IpAddress : null, admin ? a.UserAgent : null)).ToList(),
        SwitchWorkflow.CustomerCanCancel(r.Status),
        SwitchWorkflow.CustomerCanReply(r.Status));

    private static SwitchRequestListItem ToListItem(SwitchRequest r, string? householdName) => new(
        r.Id, r.ContractId, r.Category, r.Status, r.CurrentProviderName, r.CurrentPlanName, r.NewProviderName, r.NewPlanName,
        r.SwitchDate, r.NewCost, r.Savings, r.Months, r.CreatedAt, r.UpdatedAt,
        r.StatusChanges.Where(c => c.Actor == SwitchRequestActor.Admin && c.Note != null)
            .OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id).Select(c => c.Note).FirstOrDefault(),
        householdName);

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
    private static string? Truncate(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];

    private static ServiceResult<SwitchRequestResponse> NotFound() =>
        ServiceResult<SwitchRequestResponse>.Fail(ServiceError.NotFound, "Užklausa nerasta.");
    private static ServiceResult<SwitchRequestResponse> Invalid(string message) =>
        ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Validation, message);
    private static ServiceResult<SwitchRequestResponse> OpenExists() =>
        ServiceResult<SwitchRequestResponse>.Fail(ServiceError.Conflict, "Šiai sutarčiai jau yra vykdoma keitimo užklausa.");
}
