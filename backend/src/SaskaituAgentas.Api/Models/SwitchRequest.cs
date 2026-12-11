namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Kliento užklausa „Sutvarkyk už mane“: pakeisti dabartinės sutarties teikėją į pasirinktą katalogo pasiūlymą.
/// Laikoma momentinė kliento patvirtintos suvestinės kopija (kaina, sutaupymas, mokesčiai, sąlygos), kad vėliau
/// pasikeitus katalogui ar sutarčiai būtų matyti, ką klientas patvirtino.
/// </summary>
public class SwitchRequest
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    /// <summary>Keičiama sutartis. Null – sutartis vėliau ištrinta (užklausos istorija lieka).</summary>
    public Guid? ContractId { get; set; }
    public Contract? Contract { get; set; }

    /// <summary>Palyginimas, iš kurio pasirinktas pasiūlymas. Null – palyginimas ištrintas.</summary>
    public Guid? RecommendationId { get; set; }
    public Recommendation? Recommendation { get; set; }

    /// <summary>Pasirinktas katalogo planas. Null – planas vėliau ištrintas iš katalogo.</summary>
    public Guid? ServicePlanId { get; set; }
    public ServicePlan? ServicePlan { get; set; }

    public Guid? CreatedByUserId { get; set; }

    public SwitchRequestStatus Status { get; set; } = SwitchRequestStatus.New;

    public ContractCategory Category { get; set; }
    public required string CurrentProviderName { get; set; }
    public string? CurrentPlanName { get; set; }
    public required string NewProviderName { get; set; }
    public required string NewPlanName { get; set; }

    /// <summary>Pageidaujama keitimo data ir nuo kada skaičiuota nauja kaina.</summary>
    public DateOnly SwitchDate { get; set; }
    public DateOnly PeriodStart { get; set; }
    public int Months { get; set; }

    /// <summary>Dabartinė ir nauja kaina per laikotarpį, €; sutaupymas = dabartinė − nauja.</summary>
    public decimal CurrentCost { get; set; }
    public decimal NewCost { get; set; }
    public decimal Savings { get; set; }

    /// <summary>Visi vienkartiniai keitimo mokesčiai (aktyvacija + dabartinės sutarties nutraukimas), €.</summary>
    public decimal OneTimeFees { get; set; }

    /// <summary>Patvirtinta suvestinė (<c>SwitchSummary</c>, JSON).</summary>
    public required string SummaryJson { get; set; }

    /// <summary>Kada klientas patvirtino, kad susipažino su suvestine.</summary>
    public DateTimeOffset SummaryConfirmedAt { get; set; }

    /// <summary>Kontaktinis telefonas teikėjo / vadybininko klausimams.</summary>
    public string? ContactPhone { get; set; }
    public string? CustomerNote { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }

    // --- Rezultatas (ADM-06): registruoja administratorius, kai keitimas užbaigtas. Klientui nerodoma. ---

    /// <summary>Faktinis sutaupymas, € per <see cref="ActualSavingsMonths"/> mėn. (neigiamas – kainavo daugiau).</summary>
    public decimal? ActualSavings { get; set; }
    public int? ActualSavingsMonths { get; set; }
    public string? ActualSavingsNote { get; set; }
    public DateTimeOffset? ActualSavingsRecordedAt { get; set; }
    public Guid? ActualSavingsRecordedByUserId { get; set; }

    /// <summary>Paslaugos mokestis, €. Įvedamas rankiniu būdu – kainodara dar nenuspręsta.</summary>
    public decimal? ServiceFee { get; set; }
    public string? ServiceFeeNote { get; set; }
    /// <summary>Kada klientas sumokėjo; null – dar nesumokėta.</summary>
    public DateOnly? ServiceFeePaidOn { get; set; }
    public DateTimeOffset? ServiceFeeRecordedAt { get; set; }
    public Guid? ServiceFeeRecordedByUserId { get; set; }

    public List<SwitchRequestStatusChange> StatusChanges { get; set; } = [];
    public List<CustomerAuthorization> Authorizations { get; set; } = [];
    public List<SwitchRequestNote> Notes { get; set; } = [];
}

/// <summary>Vidinė administratoriaus pastaba (ADM-05). Klientas jų nemato.</summary>
public class SwitchRequestNote
{
    public Guid Id { get; set; }
    public Guid SwitchRequestId { get; set; }
    public SwitchRequest? SwitchRequest { get; set; }
    public Guid? AuthorUserId { get; set; }
    public required string AuthorName { get; set; }
    public required string Text { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Keitimo užklausos būsena.</summary>
public enum SwitchRequestStatus
{
    /// <summary>Ką tik pateikta, dar neperžiūrėta.</summary>
    New,

    /// <summary>Vadybininkas tikrina duomenis ir pasiūlymą.</summary>
    Reviewing,

    /// <summary>Laukiama kliento atsakymo ar papildomos informacijos.</summary>
    AwaitingCustomer,

    /// <summary>Keitimas vykdomas pas teikėjus.</summary>
    InProgress,

    /// <summary>Teikėjas pakeistas.</summary>
    Completed,

    /// <summary>Atšaukta (kliento ar vadybininko).</summary>
    Cancelled,
}

/// <summary>Kas pakeitė būseną.</summary>
public enum SwitchRequestActor
{
    Customer,
    Admin,
}

/// <summary>Būsenos pasikeitimo įrašas – kliento matoma užklausos eiga.</summary>
public class SwitchRequestStatusChange
{
    public Guid Id { get; set; }
    public Guid SwitchRequestId { get; set; }
    public SwitchRequest? SwitchRequest { get; set; }

    /// <summary>Ankstesnė būsena; null – užklausos sukūrimas.</summary>
    public SwitchRequestStatus? FromStatus { get; set; }
    public SwitchRequestStatus ToStatus { get; set; }

    /// <summary>Komentaras klientui (pvz. ko trūksta) arba kliento atsakymas.</summary>
    public string? Note { get; set; }

    public SwitchRequestActor Actor { get; set; }
    public Guid? ChangedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
