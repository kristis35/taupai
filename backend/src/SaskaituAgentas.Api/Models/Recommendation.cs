namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Išsaugotas pasiūlymų palyginimas sutarčiai: kriterijai, skaičiavimo prielaidos ir rezultatai (JSON momentinė kopija –
/// vėliau pasikeitus katalogo kainoms, rezultatas lieka toks, koks buvo parodytas vartotojui).
/// </summary>
public class Recommendation
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }
    public Guid ContractId { get; set; }
    public Contract? Contract { get; set; }
    public Guid? CreatedByUserId { get; set; }

    public ContractCategory Category { get; set; }

    /// <summary>Pirmasis palyginimo mėnuo (kada pereitų pas naują teikėją).</summary>
    public DateOnly PeriodStart { get; set; }
    public int Months { get; set; }

    /// <summary>Dabartinės sutarties kaina per laikotarpį, €.</summary>
    public decimal CurrentCost { get; set; }

    /// <summary>Didžiausias sutaupymas per laikotarpį, €; null – tinkamų pasiūlymų nėra.</summary>
    public decimal? BestSavings { get; set; }
    public int EligibleCount { get; set; }

    /// <summary>Vartotojo kriterijai (<c>RecommendationCriteria</c>).</summary>
    public required string CriteriaJson { get; set; }

    /// <summary>Skaičiavimo prielaidos (<c>CalculationAssumptions</c>).</summary>
    public required string AssumptionsJson { get; set; }

    /// <summary>Pasiūlymai su skaičiavimais ir netinkami su priežastimis (<c>RecommendationResult</c>).</summary>
    public required string ResultJson { get; set; }

    /// <summary>Kas paruošė: klientas pats (matomas iš karto) ar administratorius (matomas tik išsiuntus).</summary>
    public RecommendationOrigin Origin { get; set; } = RecommendationOrigin.Customer;

    /// <summary>Juodraštis klientui nematomas; kliento paties sukurti palyginimai iš karto <see cref="RecommendationStatus.Sent"/>.</summary>
    public RecommendationStatus Status { get; set; } = RecommendationStatus.Sent;

    /// <summary>Administratoriaus rekomenduojamas pasiūlymas (turi būti tarp matomų).</summary>
    public Guid? RecommendedPlanId { get; set; }

    /// <summary>Pasiūlymai, kurių administratorius nerodo klientui (pvz. netinka dėl žinomų aplinkybių).</summary>
    public List<Guid> HiddenPlanIds { get; set; } = [];

    /// <summary>Administratoriaus komentaras klientui.</summary>
    public string? AdminNote { get; set; }

    /// <summary>Kas patvirtino ir išsiuntė klientui.</summary>
    public Guid? ReviewedByUserId { get; set; }
    public DateTimeOffset? SentAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public enum RecommendationOrigin
{
    /// <summary>Klientas palygino pats.</summary>
    Customer,

    /// <summary>Paruošė administratorius (peržiūrima ir tvirtinama prieš siunčiant).</summary>
    Admin,
}

public enum RecommendationStatus
{
    /// <summary>Administratoriaus juodraštis – klientas nemato.</summary>
    Draft,

    /// <summary>Matoma klientui.</summary>
    Sent,
}
