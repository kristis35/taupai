using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Switching;

/// <summary>
/// Sutikimų ir įgaliojimų tekstai. Pakeitus tekstą būtina padidinti <see cref="Version"/>: klientas patvirtina
/// konkrečią versiją, o pasenusi versija atmetama (klientas turi perskaityti naują tekstą).
/// </summary>
public static class ConsentTexts
{
    public const string Version = "2026-12-11";

    public static readonly AuthorizationType[] Required = [AuthorizationType.SwitchMandate, AuthorizationType.DataSharing];

    public static string Title(AuthorizationType type) => type switch
    {
        AuthorizationType.SwitchMandate => "Įgaliojimas pakeisti teikėją",
        AuthorizationType.DataSharing => "Sutikimas perduoti duomenis teikėjams",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };

    public static string Text(AuthorizationType type, string currentProvider, string newProvider, string newPlan) => type switch
    {
        AuthorizationType.SwitchMandate =>
            $"Įgalioju SąskaitųAgentas.lt mano vardu užsakyti teikėjo „{newProvider}“ planą „{newPlan}“ " +
            $"pagal patvirtintą suvestinę ir, kai to reikia keitimui, pateikti prašymą nutraukti dabartinę sutartį su „{currentProvider}“. " +
            "Naują sutartį pasirašysiu pats (-i) arba ji bus sudaryta tik man patvirtinus teikėjo sąlygas. " +
            "Įgaliojimas galioja tik šiai keitimo užklausai ir baigiasi ją užbaigus arba atšaukus; atšaukti galiu bet kada, kol keitimas nepradėtas vykdyti.",
        AuthorizationType.DataSharing =>
            $"Sutinku, kad mano vardas, pavardė, kontaktai, adresas ir dabartinės sutarties duomenys (sutarties numeris, planas, kaina) " +
            $"būtų perduoti teikėjams „{newProvider}“ ir „{currentProvider}“ tik šiam keitimui atlikti. " +
            "Duomenys nebus naudojami kitais tikslais; sutikimą galiu atšaukti atšaukdamas (-a) užklausą.",
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
