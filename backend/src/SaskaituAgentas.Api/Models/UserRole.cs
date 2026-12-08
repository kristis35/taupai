namespace SaskaituAgentas.Api.Models;

/// <summary>Vartotojo vaidmuo visoje sistemoje (skirtingai nuo <see cref="HouseholdRole"/>, kuris galioja namų ūkio viduje).</summary>
public enum UserRole
{
    /// <summary>Įprastas klientas: mato ir tvarko tik savo namų ūkį.</summary>
    Customer,

    /// <summary>Paslaugos administratorius: prieiga prie administravimo maršrutų (<c>/api/admin/*</c>).</summary>
    Admin,
}
