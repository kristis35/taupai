namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Plano kaina laikotarpiui [<see cref="ValidFrom"/>; <see cref="ValidTo"/>]. Vieno plano versijos nepersidengia.
/// Visos sumos – su PVM, galutinės vartotojui (elektrai – su persiuntimu).
/// </summary>
public class PlanPriceVersion
{
    public Guid Id { get; set; }
    public Guid ServicePlanId { get; set; }
    public ServicePlan? ServicePlan { get; set; }

    public DateOnly ValidFrom { get; set; }

    /// <summary>Paskutinė galiojimo diena (imtinai); null – iki kitos versijos / neribotai.</summary>
    public DateOnly? ValidTo { get; set; }

    /// <summary>Mėnesio (abonentinis) mokestis, €.</summary>
    public decimal MonthlyFee { get; set; }

    /// <summary>Elektros kWh kaina, €/kWh (vienos laiko zonos). Kitoms paslaugoms – null.</summary>
    public decimal? EnergyPricePerKwh { get; set; }

    /// <summary>Mėnesio mokestis su nuolaida pirmiesiems <see cref="DiscountMonths"/> mėnesiams.</summary>
    public decimal? DiscountedMonthlyFee { get; set; }
    public int? DiscountMonths { get; set; }

    /// <summary>Vienkartinis mokestis jungiantis (aktyvacija, pajungimas), €.</summary>
    public decimal? OneTimeFee { get; set; }

    /// <summary>Kur kaina patikrinta (gali skirtis nuo plano puslapio, pvz. kainų archyvas).</summary>
    public required string SourceUrl { get; set; }

    /// <summary>Kada kaina paskutinį kartą patikrinta šaltinyje.</summary>
    public DateOnly CheckedAt { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Ar versija galioja <paramref name="date"/> dieną.</summary>
    public bool CoversDate(DateOnly date) => ValidFrom <= date && (ValidTo is not { } to || date <= to);
}
