namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Teikėjo pasiūlymas (planas) kataloge: paslaugos parametrai ir sutarties sąlygos. Kainos – atskirai, laike
/// besikeičiančiose <see cref="PlanPriceVersion"/> versijose, kad būtų galima skaičiuoti ateities kainas ir matyti istoriją.
/// </summary>
public class ServicePlan
{
    public Guid Id { get; set; }
    public Guid ProviderId { get; set; }
    public Provider? Provider { get; set; }

    public ContractCategory Category { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }

    /// <summary>Pasiūlymo puslapis teikėjo svetainėje – iš jo patikrinamos sąlygos.</summary>
    public required string SourceUrl { get; set; }

    /// <summary>Neaktyvus planas nerekomenduojamas (istorija lieka).</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Nuo kada pasiūlymą galima užsisakyti. Null – nuo seno.</summary>
    public DateOnly? AvailableFrom { get; set; }

    /// <summary>Iki kada (imtinai) pasiūlymą galima užsisakyti, pvz. riboto laiko akcija. Null – neterminuotai.</summary>
    public DateOnly? AvailableUntil { get; set; }

    /// <summary>Įsipareigojimo laikotarpis mėnesiais; 0 – be įsipareigojimo; null – nežinomas (nepatikrintas).</summary>
    public int? ContractTermMonths { get; set; }

    /// <summary>Išankstinio šio plano nutraukimo mokestis, € (informacijai; null – nežinomas).</summary>
    public decimal? EarlyTerminationFee { get; set; }

    /// <summary>Tik naujiems teikėjo klientams – esamam to paties teikėjo klientui nerekomenduojamas.</summary>
    public bool NewCustomersOnly { get; set; }

    /// <summary>Miestai / savivaldybės, kuriuose teikiama; tuščias – visoje Lietuvoje.</summary>
    public List<string> Regions { get; set; } = [];

    /// <summary>Paslauga teikiama tik esant techninėms galimybėms adresu (pvz. šviesolaidis) – reikia pasitikrinti.</summary>
    public bool RequiresAvailabilityCheck { get; set; }

    // --- Elektra ---
    public ElectricityPricing? ElectricityPricing { get; set; }

    /// <summary>Kainos fiksavimo laikotarpis mėnesiais (fiksuotos kainos elektros planams).</summary>
    public int? PriceFixedMonths { get; set; }

    /// <summary>Didžiausias metinis suvartojimas, kuriam planas taikomas (pvz. visuomeninis tiekimas – iki 1000 kWh).</summary>
    public int? MaxAnnualConsumptionKwh { get; set; }

    // --- Mobilusis ryšys ---
    /// <summary>Duomenų kiekis per mėnesį, GB; nenaudojamas, kai <see cref="DataUnlimited"/>.</summary>
    public decimal? DataGb { get; set; }
    public bool DataUnlimited { get; set; }
    public bool MinutesUnlimited { get; set; }

    // --- Internetas ---
    /// <summary>Didžiausia parsiuntimo sparta, Mb/s.</summary>
    public int? DownloadMbps { get; set; }
    public InternetTechnology? InternetTechnology { get; set; }

    // --- TV ir prenumeratos (NEXT-03) ---
    public SubscriptionKind? SubscriptionKind { get; set; }

    /// <summary>Kiek asmenų gali naudotis (šeimos / duo planai). Null – vienas.</summary>
    public int? MaxUsers { get; set; }

    /// <summary>Atsiskaitymo periodas. Kainos versijų <c>MonthlyFee</c> – visada mėnesio ekvivalentas.</summary>
    public BillingCycle BillingCycle { get; set; } = BillingCycle.Monthly;

    // --- Automatinis kainų gavimas (NEXT-04) ---

    /// <summary>Plano identifikatorius kainų šaltinyje (tiekėjo kainoraščio sraute) – pagal jį susiejamos kainos.</summary>
    public string? ExternalId { get; set; }

    /// <summary>
    /// Biržos kainos elektros planams: kWh kaina = mėnesio vidutinė biržos kaina (€/kWh) × (1 + PVM) + šis priedas
    /// (tiekėjo marža ir persiuntimas su PVM, €/kWh). Null – automatiškai neskaičiuojama.
    /// </summary>
    public decimal? ExchangeAddOnPerKwh { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<PlanPriceVersion> PriceVersions { get; set; } = [];
}

/// <summary>Elektros kainodara.</summary>
public enum ElectricityPricing
{
    /// <summary>Fiksuota kWh kaina sutartam laikotarpiui.</summary>
    Fixed,

    /// <summary>Susieta su „Nord Pool“ biržos kaina.</summary>
    Exchange,

    /// <summary>Visuomeninis tiekimas – kainą tvirtina VERT, keičiasi kas pusmetį.</summary>
    Regulated,
}

public enum InternetTechnology
{
    Fiber,
    Cable,
    Mobile,
    Other,
}
