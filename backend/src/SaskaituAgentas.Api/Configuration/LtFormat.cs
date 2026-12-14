using System.Globalization;

namespace SaskaituAgentas.Api.Configuration;

/// <summary>
/// Sumos klientams rodomuose tekstuose lietuviškai („9,99 €“). Formatas aprašytas ranka, kad nepriklausytų nuo
/// serverio kultūros ir ICU (konteineryje gali būti invariant režimas).
/// </summary>
public static class LtFormat
{
    private static readonly NumberFormatInfo Numbers = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = " " };

    /// <summary>„1 234,50 €“.</summary>
    public static string Eur(decimal value) => value.ToString("#,0.00", Numbers) + " €";
}
