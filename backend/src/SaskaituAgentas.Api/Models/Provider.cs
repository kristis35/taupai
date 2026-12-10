namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Paslaugų teikėjas (pvz. Ignitis, Telia). Bendras visiems namų ūkiams katalogas – sutartys į jį rodo per
/// <see cref="Contract.ProviderId"/>, o pagal jį vėliau ieškoma pigesnių pasiūlymų.
/// </summary>
public class Provider
{
    public Guid Id { get; set; }
    public required string Name { get; set; }

    /// <summary>Kurias paslaugas teikėjas teikia – pagal tai filtruojamas pasirinkimas sutarties formoje.</summary>
    public List<ContractCategory> Categories { get; set; } = [];

    public string? Website { get; set; }

    /// <summary>Neaktyvaus teikėjo negalima pasirinkti naujoms sutartims (esamos lieka).</summary>
    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<Contract> Contracts { get; set; } = [];
    public List<ServicePlan> Plans { get; set; } = [];
}
