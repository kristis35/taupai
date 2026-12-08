namespace SaskaituAgentas.Api.Models;

/// <summary>Sutarties būsena, apskaičiuojama pagal pabaigos datą ir namų ūkio priminimo nustatymą (DB nesaugoma).</summary>
public enum ContractStatus
{
    /// <summary>Galioja (arba neterminuota).</summary>
    Active,

    /// <summary>Iki pabaigos liko ne daugiau nei <see cref="Household.RenewalReminderDays"/> dienų – laikas tikrinti kainas.</summary>
    ExpiringSoon,

    /// <summary>Pabaigos data jau praėjo.</summary>
    Expired,
}
