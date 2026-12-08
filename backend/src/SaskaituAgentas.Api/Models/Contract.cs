namespace SaskaituAgentas.Api.Models;

/// <summary>Namų ūkio sutartis su paslaugų teikėju (elektra, mobilusis ryšys ir t. t.).</summary>
public class Contract
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    public ContractCategory Category { get; set; }

    /// <summary>Teikėjas iš katalogo. Null – teikėjo kataloge nėra, žinomas tik <see cref="ProviderName"/>.</summary>
    public Guid? ProviderId { get; set; }
    public Provider? Provider { get; set; }

    /// <summary>Teikėjo pavadinimas. Pasirinkus teikėją iš katalogo – nukopijuojamas jo pavadinimas.</summary>
    public required string ProviderName { get; set; }

    public string? PlanName { get; set; }

    /// <summary>Sutarties / kliento numeris pas teikėją – reikalingas keičiant teikėją.</summary>
    public string? ContractNumber { get; set; }

    public decimal MonthlyCost { get; set; }

    public DateOnly? StartDate { get; set; }

    /// <summary>Terminuotos sutarties pabaiga – pagal ją tikrinamos kainos prieš atnaujinimą.</summary>
    public DateOnly? EndDate { get; set; }

    public string? Notes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<Document> Documents { get; set; } = [];
}
