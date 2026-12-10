using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Offers;

/// <summary>Vartotojo poreikiai, pagal kuriuos atrenkami pasiūlymai (visi neprivalomi).</summary>
public record EligibilityNeeds(
    /// <summary>Elektros suvartojimas per mėnesį, kWh (metinis = ×12).</summary>
    decimal MonthlyKwh,
    decimal? MinDataGb,
    bool RequireUnlimitedData,
    int? MinDownloadMbps,
    /// <summary>Ilgiausias priimtinas įsipareigojimas, mėn.; 0 – tik be įsipareigojimo.</summary>
    int? MaxContractTermMonths,
    /// <summary>Elektros kainodaros, kurios tinka; tuščias – visos.</summary>
    IReadOnlyCollection<ElectricityPricing> ElectricityPricing);

/// <summary>Tinkamumo patikros rezultatas: <see cref="Reasons"/> – kodėl netinka; <see cref="Warnings"/> – ką pasitikrinti.</summary>
public record EligibilityResult(bool IsEligible, IReadOnlyList<string> Reasons, IReadOnlyList<string> Warnings);

/// <summary>
/// Pasiūlymų tinkamumo filtrai (OFF-04): pagal paslaugos parametrus, vartojimą ir sutarties sąlygas. Grąžina ne tik
/// „tinka / netinka“, bet ir priežastis, kad vartotojas matytų, kodėl pasiūlymas atmestas.
/// </summary>
public static class OfferEligibility
{
    public static EligibilityResult Check(
        ServicePlan plan, Contract current, Household household, EligibilityNeeds needs, DateOnly today)
    {
        var reasons = new List<string>();
        var warnings = new List<string>();

        // Katalogo būsena ir pasiūlymo galiojimas
        if (plan.Category != current.Category)
            reasons.Add("Kita paslaugos kategorija.");
        if (!plan.IsActive || plan.Provider is { IsActive: false })
            reasons.Add("Pasiūlymas neaktyvus.");
        if (plan.AvailableFrom is { } from && from > today)
            reasons.Add($"Pasiūlymą bus galima užsisakyti tik nuo {from:yyyy-MM-dd}.");
        if (plan.AvailableUntil is { } until && until < today)
            reasons.Add($"Pasiūlymas galiojo iki {until:yyyy-MM-dd}.");
        else if (plan.AvailableUntil is { } soon)
            warnings.Add($"Pasiūlymą galima užsisakyti tik iki {soon:yyyy-MM-dd}.");
        if (plan.PriceVersions.Count == 0)
            reasons.Add("Kataloge nėra šio plano kainos.");

        // Dabartinis teikėjas / planas
        var sameProvider = current.ProviderId is { } providerId
            ? plan.ProviderId == providerId
            : plan.Provider is { } p && string.Equals(p.Name, current.ProviderName.Trim(), StringComparison.OrdinalIgnoreCase);
        if (sameProvider && current.PlanName is { } planName
            && string.Equals(plan.Name.Trim(), planName.Trim(), StringComparison.OrdinalIgnoreCase))
            reasons.Add("Tai jūsų dabartinis planas.");
        if (sameProvider && plan.NewCustomersOnly)
            reasons.Add("Pasiūlymas tik naujiems teikėjo klientams.");

        // Vietovė
        if (plan.Regions.Count > 0)
        {
            if (string.IsNullOrWhiteSpace(household.City))
                warnings.Add($"Teikiama tik: {string.Join(", ", plan.Regions)}. Namų ūkio miestas nenurodytas.");
            else if (!plan.Regions.Any(r => string.Equals(r.Trim(), household.City.Trim(), StringComparison.OrdinalIgnoreCase)))
                reasons.Add($"Neteikiama vietovėje „{household.City}“.");
        }
        if (plan.RequiresAvailabilityCheck)
            warnings.Add("Teikiama esant techninėms galimybėms – pasitikrinkite savo adresu.");

        // Paslaugos parametrai ir vartojimas
        switch (plan.Category)
        {
            case ContractCategory.Electricity:
                var annualKwh = needs.MonthlyKwh * 12;
                if (plan.MaxAnnualConsumptionKwh is { } max && annualKwh > max)
                    reasons.Add($"Skirtas suvartojantiems iki {max} kWh per metus (jūsų – apie {annualKwh:0} kWh).");
                if (needs.ElectricityPricing.Count > 0 && plan.ElectricityPricing is { } pricing
                    && !needs.ElectricityPricing.Contains(pricing))
                    reasons.Add("Netinkamas kainodaros tipas.");
                break;

            case ContractCategory.Mobile:
                if (needs.RequireUnlimitedData && !plan.DataUnlimited)
                    reasons.Add("Reikia neribotų duomenų.");
                else if (needs.MinDataGb is { } minGb && !plan.DataUnlimited && (plan.DataGb ?? 0) < minGb)
                    reasons.Add($"Per mažai duomenų: {plan.DataGb ?? 0:0.##} GB (reikia bent {minGb:0.##} GB).");
                break;

            case ContractCategory.Internet:
                if (needs.MinDownloadMbps is { } minMbps)
                {
                    if (plan.DownloadMbps is not { } mbps)
                        warnings.Add("Interneto sparta nenurodyta.");
                    else if (mbps < minMbps)
                        reasons.Add($"Per maža sparta: {mbps} Mb/s (reikia bent {minMbps} Mb/s).");
                }
                break;
        }

        // Sutarties sąlygos
        if (needs.MaxContractTermMonths is { } maxTerm)
        {
            if (plan.ContractTermMonths is not { } term)
                warnings.Add("Įsipareigojimo terminas nežinomas – pasitikrinkite sąlygas.");
            else if (term > maxTerm)
                reasons.Add(maxTerm == 0
                    ? $"Reikalauja {term} mėn. įsipareigojimo (norite be įsipareigojimo)."
                    : $"Per ilgas įsipareigojimas: {term} mėn. (daugiausia {maxTerm} mėn.).");
        }

        return new EligibilityResult(reasons.Count == 0, reasons, warnings);
    }
}
