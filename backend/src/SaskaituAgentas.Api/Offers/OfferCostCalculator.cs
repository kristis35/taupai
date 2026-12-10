using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Offers;

/// <summary>Vieno mėnesio kaina palyginime.</summary>
public record MonthCost(DateOnly Month, decimal Amount);

/// <summary>Dabartinės sutarties kaina per palyginimo laikotarpį.</summary>
public record CurrentCostBreakdown(IReadOnlyList<MonthCost> Months, decimal Total);

/// <summary>Pasiūlymo kaina per palyginimo laikotarpį su sudedamosiomis dalimis.</summary>
public record OfferCostBreakdown(
    IReadOnlyList<MonthCost> Months,
    /// <summary>Mėnesio mokesčiai (su nuolaidomis).</summary>
    decimal MonthlyFees,
    /// <summary>Elektros energija (kWh × kaina); kitoms paslaugoms 0.</summary>
    decimal Energy,
    /// <summary>Nuolaidų suma, palyginti su įprastu mėnesio mokesčiu.</summary>
    decimal Discounts,
    /// <summary>Vienkartiniai naujo plano mokesčiai (aktyvacija, pajungimas).</summary>
    decimal OneTimeFees,
    /// <summary>Dabartinės sutarties išankstinio nutraukimo mokestis (keitimo kaina).</summary>
    decimal SwitchingFee,
    decimal Total,
    /// <summary>Kainų versijos, naudotos skaičiuojant (chronologiškai).</summary>
    IReadOnlyList<Guid> PriceVersionIds,
    /// <summary>Mėnesiai, kuriems kataloge kainos nėra ir imta artimiausia žinoma.</summary>
    IReadOnlyList<DateOnly> ExtrapolatedMonths);

/// <summary>
/// 12 mėnesių kaštų palyginimas (OFF-05). Laikotarpis prasideda <c>periodStart</c> (mėnesio pirmąją dieną – nuo kada
/// galiotų naujas planas). Kiekvieno mėnesio kaina imama pagal tą mėnesį galiojančią kainos versiją, todėl įvertinami
/// ir jau paskelbti kainų pokyčiai (pvz. visuomeninio tiekimo kaina nuo sausio 1 d.).
/// </summary>
public static class OfferCostCalculator
{
    public const int DefaultMonths = 12;

    /// <summary>Dabartinė sutartis: kiekvieno mėnesio kaina pirmąją jo dieną (pasibaigus nuolaidai – kaina be nuolaidos).</summary>
    public static CurrentCostBreakdown CurrentCost(Contract contract, DateOnly periodStart, int months = DefaultMonths)
    {
        var list = Enumerable.Range(0, months)
            .Select(i => periodStart.AddMonths(i))
            .Select(month => new MonthCost(month, ContractPricing.MonthlyCostOn(contract, month)))
            .ToList();
        return new CurrentCostBreakdown(list, list.Sum(m => m.Amount));
    }

    /// <summary>Ar keičiant teikėją <paramref name="switchDate"/> dieną tektų mokėti dabartinės sutarties nutraukimo mokestį.</summary>
    public static bool TerminationFeeApplies(Contract contract, DateOnly switchDate) =>
        contract.TerminationFee is > 0 && contract.EndDate is { } end && switchDate <= end;

    /// <summary>Pasiūlymo kaina. <paramref name="monthlyKwh"/> naudojamas tik planams su kWh kaina.</summary>
    public static OfferCostBreakdown OfferCost(
        ServicePlan plan, DateOnly periodStart, decimal monthlyKwh, decimal switchingFee, int months = DefaultMonths)
    {
        var versions = plan.PriceVersions.OrderBy(v => v.ValidFrom).ToList();
        if (versions.Count == 0)
            throw new InvalidOperationException($"Planas {plan.Id} neturi kainų.");

        var monthCosts = new List<MonthCost>(months);
        var used = new List<Guid>();
        var extrapolated = new List<DateOnly>();
        decimal fees = 0, energy = 0, discounts = 0;

        for (var i = 0; i < months; i++)
        {
            var month = periodStart.AddMonths(i);
            var version = versions.FirstOrDefault(v => v.CoversDate(month));
            if (version is null)
            {
                // Kainos tam mėnesiui nėra: imama paskutinė ankstesnė (laikoma nepakitusia), o jei jos nėra – pirmoji būsima.
                version = versions.LastOrDefault(v => v.ValidFrom <= month) ?? versions[0];
                extrapolated.Add(month);
            }
            if (!used.Contains(version.Id)) used.Add(version.Id);

            var fee = version.MonthlyFee;
            if (version.DiscountedMonthlyFee is { } discounted && i < (version.DiscountMonths ?? 0))
            {
                discounts += fee - discounted;
                fee = discounted;
            }
            var monthEnergy = (version.EnergyPricePerKwh ?? 0) * monthlyKwh;

            fees += fee;
            energy += monthEnergy;
            monthCosts.Add(new MonthCost(month, Round(fee + monthEnergy)));
        }

        // Vienkartinis mokestis – pagal pirmąjį mėnesį galiojančią versiją.
        var oneTime = versions.FirstOrDefault(v => v.Id == used[0])?.OneTimeFee ?? 0;
        if (monthCosts.Count > 0)
            monthCosts[0] = monthCosts[0] with { Amount = monthCosts[0].Amount + oneTime + switchingFee };

        // Suma – iš suapvalintų mėnesių, kad sutaptų su rodoma lentele.
        var total = monthCosts.Sum(m => m.Amount);
        return new OfferCostBreakdown(
            monthCosts, Round(fees), Round(energy), Round(discounts), oneTime, switchingFee, total, used, extrapolated);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
