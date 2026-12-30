namespace SaskaituAgentas.Api.Models;

/// <summary>Vartotojo vaidmuo namų ūkyje.</summary>
public enum HouseholdRole
{
    /// <summary>Gali tvarkyti narius, įgalioti keitimus, mokėti ir keisti namų ūkio nustatymus. Savininkų gali būti keli.</summary>
    Owner,

    /// <summary>Šeimos narys: tvarko sutartis ir dokumentus, lygina pasiūlymus.</summary>
    Member,

    /// <summary>Tik peržiūra: mato sutartis, palyginimus ir ataskaitas, bet nieko nekeičia.</summary>
    Viewer,
}
