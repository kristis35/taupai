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

    public DateTimeOffset CreatedAt { get; set; }
}
