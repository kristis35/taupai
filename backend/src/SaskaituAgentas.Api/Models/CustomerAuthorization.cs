namespace SaskaituAgentas.Api.Models;

/// <summary>
/// Kliento sutikimas ar įgaliojimas, užregistruotas atskirai nuo užklausos (SW-04): kiekvienas tipas – atskiras įrašas
/// su tikslia tuo metu rodyto teksto kopija, versija, laiku ir kas bei iš kur jį davė. Įrašai nekeičiami; atšaukus
/// užklausą sutikimas atšaukiamas (<see cref="RevokedAt"/>), bet neištrinamas.
/// </summary>
public class CustomerAuthorization
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    /// <summary>Užklausa, kuriai suteiktas sutikimas (įgaliojimas galioja tik jai).</summary>
    public Guid SwitchRequestId { get; set; }
    public SwitchRequest? SwitchRequest { get; set; }

    public AuthorizationType Type { get; set; }

    /// <summary>Sutikimo teksto versija (<c>ConsentTexts.Version</c>).</summary>
    public required string TextVersion { get; set; }

    /// <summary>Tikslus klientui parodytas tekstas (su teikėjų pavadinimais).</summary>
    public required string Text { get; set; }

    /// <summary>Sutikimą davęs vartotojas; vardas ir el. paštas nukopijuojami, jei paskyra vėliau ištrinama.</summary>
    public Guid? UserId { get; set; }
    public required string GrantedByName { get; set; }
    public required string GrantedByEmail { get; set; }
    public DateTimeOffset GrantedAt { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? RevokedByUserId { get; set; }
    public string? RevocationReason { get; set; }
}

public enum AuthorizationType
{
    /// <summary>Įgaliojimas kliento vardu užsakyti naują planą ir nutraukti dabartinę sutartį.</summary>
    SwitchMandate,

    /// <summary>Sutikimas perduoti kliento duomenis naujam (ir dabartiniam) teikėjui keitimui atlikti.</summary>
    DataSharing,
}
