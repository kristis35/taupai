namespace SaskaituAgentas.Api.Models;

/// <summary>Sutarties kainos skaičiavimas konkrečią dieną, atsižvelgiant į nuolaidos galiojimą.</summary>
public static class ContractPricing
{
    /// <summary>Ar <paramref name="date"/> dieną nuolaida jau pasibaigė (pabaigos diena dar su nuolaida).</summary>
    public static bool DiscountEndedOn(Contract c, DateOnly date) =>
        c.DiscountEndDate is { } end && date > end;

    /// <summary>
    /// Mėnesio kaina <paramref name="date"/> dieną: pasibaigus nuolaidai – kaina be nuolaidos (jei žinoma),
    /// kitaip <see cref="Contract.MonthlyCost"/>.
    /// </summary>
    public static decimal MonthlyCostOn(Contract c, DateOnly date) =>
        DiscountEndedOn(c, date) && c.MonthlyCostAfterDiscount is { } after ? after : c.MonthlyCost;
}
