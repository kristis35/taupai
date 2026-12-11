using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

/// <summary>Kuriam palyginimo pasiūlymui rodyti suvestinę prieš patvirtinimą.</summary>
public record SwitchPreviewRequest([Required] Guid RecommendationId, [Required] Guid PlanId);

/// <summary>
/// „Sutvarkyk už mane“ patvirtinimas. Klientas turi patvirtinti suvestinę ir atskirai pažymėti kiekvieną privalomą
/// sutikimą (<see cref="AuthorizationType"/>) tos versijos tekstu, kurį matė (<see cref="ConsentVersion"/>).
/// </summary>
public record CreateSwitchRequest(
    [Required] Guid RecommendationId,
    [Required] Guid PlanId,
    /// <summary>Klientas susipažino su galutine kaina, sutaupymu, mokesčiais ir sąlygomis.</summary>
    bool SummaryConfirmed,
    [Required, StringLength(32)] string ConsentVersion,
    /// <summary>Pažymėti sutikimai; būtini visi <c>ConsentTexts.Required</c>.</summary>
    [Required] List<AuthorizationType> Consents,
    [StringLength(32), RegularExpression(@"^\+?[0-9 ()-]{6,32}$", ErrorMessage = "Neteisingas telefono numeris.")] string? ContactPhone,
    [StringLength(1000)] string? Note);

public record CancelSwitchRequest([StringLength(1000)] string? Reason);

public record SwitchReplyRequest([Required, StringLength(2000, MinimumLength = 1)] string Message);

public record AdminSwitchStatusRequest([Required] SwitchRequestStatus Status, [StringLength(2000)] string? Note);

/// <summary>Mokestis suvestinėje.</summary>
public record SwitchFee(
    string Label,
    decimal Amount,
    /// <summary>Ar įskaičiuotas į galutinę kainą per laikotarpį (naujo plano nutraukimo mokestis – tik informacijai).</summary>
    bool IncludedInTotal,
    string? Note);

public record SwitchConsent(AuthorizationType Type, string Title, string Text);

/// <summary>Galutinė suvestinė prieš patvirtinimą (SW-03): kaina, sutaupymas, mokesčiai, sąlygos ir sutikimų tekstai.</summary>
public record SwitchSummary(
    Guid RecommendationId,
    Guid PlanId,
    Guid ContractId,
    ContractCategory Category,
    string CurrentProviderName,
    string? CurrentPlanName,
    string? ContractNumber,
    string NewProviderName,
    string NewPlanName,
    string SourceUrl,
    DateOnly PriceCheckedAt,
    DateOnly SwitchDate,
    DateOnly PeriodStart,
    int Months,
    /// <summary>Naujo plano mėnesio mokestis ir kWh kaina pirmą mėnesį.</summary>
    decimal MonthlyFee,
    decimal? EnergyPricePerKwh,
    decimal? MonthlyKwh,
    /// <summary>Pirmo mėnesio sąskaita (be vienkartinių mokesčių).</summary>
    decimal FirstMonthCost,
    /// <summary>Galutinė kaina per laikotarpį su visais vienkartiniais mokesčiais.</summary>
    decimal NewCost,
    decimal CurrentCost,
    decimal Savings,
    decimal SavingsPercent,
    IReadOnlyList<SwitchFee> Fees,
    /// <summary>Vienkartiniai keitimo mokesčiai, įskaičiuoti į <see cref="NewCost"/>.</summary>
    decimal OneTimeFeesTotal,
    IReadOnlyList<string> Terms,
    IReadOnlyList<string> Warnings,
    DateTimeOffset CalculatedAt,
    /// <summary>Iki kada (imtinai) suvestinę galima patvirtinti; vėliau reikia palyginti iš naujo.</summary>
    DateOnly ValidUntil,
    string ConsentVersion,
    IReadOnlyList<SwitchConsent> Consents);

public record SwitchStatusChangeResponse(
    Guid Id,
    SwitchRequestStatus? FromStatus,
    SwitchRequestStatus ToStatus,
    string? Note,
    SwitchRequestActor Actor,
    DateTimeOffset CreatedAt)
{
    public static SwitchStatusChangeResponse From(SwitchRequestStatusChange c) =>
        new(c.Id, c.FromStatus, c.ToStatus, c.Note, c.Actor, c.CreatedAt);
}

/// <summary>Užregistruotas sutikimas. IP ir naršyklė rodomi tik administratoriui.</summary>
public record CustomerAuthorizationResponse(
    Guid Id,
    AuthorizationType Type,
    string Title,
    string TextVersion,
    string Text,
    string GrantedByName,
    DateTimeOffset GrantedAt,
    DateTimeOffset? RevokedAt,
    string? RevocationReason,
    string? GrantedByEmail,
    string? IpAddress,
    string? UserAgent);

/// <summary>Užklausa sąraše.</summary>
public record SwitchRequestListItem(
    Guid Id,
    Guid? ContractId,
    ContractCategory Category,
    SwitchRequestStatus Status,
    string CurrentProviderName,
    string? CurrentPlanName,
    string NewProviderName,
    string NewPlanName,
    DateOnly SwitchDate,
    decimal NewCost,
    decimal Savings,
    int Months,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    /// <summary>Paskutinis vadybininko komentaras (pvz. ko laukiama iš kliento).</summary>
    string? LastNote,
    /// <summary>Tik administratoriaus sąraše.</summary>
    string? HouseholdName);

public record SwitchRequestResponse(
    Guid Id,
    Guid? ContractId,
    Guid? ServicePlanId,
    SwitchRequestStatus Status,
    string? ContactPhone,
    string? CustomerNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset SummaryConfirmedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? CancelledAt,
    /// <summary>Patvirtinta suvestinė – tokia, kokią matė klientas.</summary>
    SwitchSummary Summary,
    /// <summary>Būsenų eiga (seniausi pirmi).</summary>
    IReadOnlyList<SwitchStatusChangeResponse> History,
    IReadOnlyList<CustomerAuthorizationResponse> Authorizations,
    bool CanCancel,
    bool CanReply);

/// <summary>Užklausa administratoriui: kliento duomenys ir galimos kitos būsenos.</summary>
public record AdminSwitchRequestResponse(
    SwitchRequestResponse Request,
    Guid HouseholdId,
    string HouseholdName,
    string? HouseholdCity,
    string? CreatedByName,
    string? CreatedByEmail,
    IReadOnlyList<SwitchRequestStatus> NextStatuses,
    /// <summary>Vidinės pastabos (naujausios pirmos) – klientas jų nemato.</summary>
    IReadOnlyList<SwitchNoteResponse> InternalNotes,
    SwitchOutcomeResponse Outcome);

public record SwitchNoteResponse(Guid Id, string AuthorName, string Text, DateTimeOffset CreatedAt);

public record AdminSwitchNoteRequest([Required, StringLength(2000, MinimumLength = 1)] string Text);

/// <summary>
/// Užbaigto keitimo rezultatas (ADM-06). Visi laukai neprivalomi; null pašalina įrašą. Paslaugos mokestis įvedamas
/// rankiniu būdu – kainodara dar nenuspręsta.
/// </summary>
public record AdminSwitchOutcomeRequest(
    /// <summary>Faktinis sutaupymas, € per <see cref="ActualSavingsMonths"/> mėn.; neigiamas – kainavo daugiau.</summary>
    [Range(-100000, 100000)] decimal? ActualSavings,
    [Range(1, 60)] int? ActualSavingsMonths,
    [StringLength(1000)] string? ActualSavingsNote,
    [Range(0, 100000)] decimal? ServiceFee,
    [StringLength(1000)] string? ServiceFeeNote,
    DateOnly? ServiceFeePaidOn);

/// <summary>Numatytas ir faktinis rezultatas.</summary>
public record SwitchOutcomeResponse(
    /// <summary>Kliento patvirtintoje suvestinėje numatytas sutaupymas per <see cref="ExpectedMonths"/> mėn.</summary>
    decimal ExpectedSavings,
    int ExpectedMonths,
    decimal? ActualSavings,
    int? ActualSavingsMonths,
    /// <summary>Faktinis sutaupymas, perskaičiuotas 12 mėn.</summary>
    decimal? ActualAnnualSavings,
    string? ActualSavingsNote,
    DateTimeOffset? ActualSavingsRecordedAt,
    decimal? ServiceFee,
    string? ServiceFeeNote,
    DateOnly? ServiceFeePaidOn,
    DateTimeOffset? ServiceFeeRecordedAt,
    /// <summary>Registruoti galima tik užbaigtai užklausai.</summary>
    bool CanRecord);
