using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;

namespace SaskaituAgentas.Api.Tests.Unit;

/// <summary>Taupymo algoritmas: 12 mėn. kaštų palyginimas (OFF-05).</summary>
public class OfferCostCalculatorTests
{
    private static readonly DateOnly Start = new(2027, 1, 1);

    private static Contract Contract(decimal monthly, DateOnly? discountEnd = null, decimal? after = null,
        DateOnly? end = null, decimal? terminationFee = null) => new()
    {
        Id = Guid.NewGuid(),
        Category = ContractCategory.Mobile,
        ProviderName = "Telia",
        MonthlyCost = monthly,
        DiscountEndDate = discountEnd,
        MonthlyCostAfterDiscount = after,
        EndDate = end,
        TerminationFee = terminationFee,
    };

    private static PlanPriceVersion Price(DateOnly from, decimal fee, DateOnly? to = null, decimal? kwh = null,
        decimal? discounted = null, int? discountMonths = null, decimal? oneTime = null) => new()
    {
        Id = Guid.NewGuid(),
        ValidFrom = from,
        ValidTo = to,
        MonthlyFee = fee,
        EnergyPricePerKwh = kwh,
        DiscountedMonthlyFee = discounted,
        DiscountMonths = discountMonths,
        OneTimeFee = oneTime,
        SourceUrl = "https://example.lt",
        CheckedAt = new DateOnly(2026, 12, 1),
    };

    private static ServicePlan Plan(params PlanPriceVersion[] prices) => new()
    {
        Id = Guid.NewGuid(),
        Name = "Planas",
        SourceUrl = "https://example.lt",
        Category = ContractCategory.Mobile,
        PriceVersions = [.. prices],
    };

    [Fact]
    public void CurrentCost_sums_twelve_months_of_the_current_price()
    {
        var result = OfferCostCalculator.CurrentCost(Contract(20m), Start);

        Assert.Equal(12, result.Months.Count);
        Assert.Equal(240m, result.Total);
        Assert.Equal(Start, result.Months[0].Month);
        Assert.Equal(Start.AddMonths(11), result.Months[^1].Month);
    }

    [Fact]
    public void CurrentCost_uses_price_after_discount_once_the_discount_ends()
    {
        // Nuolaida galioja iki kovo 31 d. imtinai: sausis–kovas po 10 €, nuo balandžio – 25 €.
        var result = OfferCostCalculator.CurrentCost(Contract(10m, new DateOnly(2027, 3, 31), 25m), Start);

        Assert.Equal(3 * 10m + 9 * 25m, result.Total);
        Assert.Equal(10m, result.Months[2].Amount);
        Assert.Equal(25m, result.Months[3].Amount);
    }

    [Fact]
    public void OfferCost_applies_promotional_months_and_one_time_fee()
    {
        var plan = Plan(Price(new DateOnly(2026, 1, 1), 15m, discounted: 5m, discountMonths: 3, oneTime: 9.99m));

        var cost = OfferCostCalculator.OfferCost(plan, Start, monthlyKwh: 0, switchingFee: 0);

        Assert.Equal(3 * 5m + 9 * 15m, cost.MonthlyFees);
        Assert.Equal(30m, cost.Discounts);
        Assert.Equal(9.99m, cost.OneTimeFees);
        Assert.Equal(3 * 5m + 9 * 15m + 9.99m, cost.Total);
        Assert.Equal(5m + 9.99m, cost.Months[0].Amount);
        Assert.Empty(cost.ExtrapolatedMonths);
    }

    [Fact]
    public void OfferCost_switches_price_version_mid_period()
    {
        var first = Price(new DateOnly(2026, 1, 1), 10m, to: new DateOnly(2027, 6, 30));
        var second = Price(new DateOnly(2027, 7, 1), 12m);

        var cost = OfferCostCalculator.OfferCost(Plan(first, second), Start, 0, 0);

        Assert.Equal(6 * 10m + 6 * 12m, cost.Total);
        Assert.Equal([first.Id, second.Id], cost.PriceVersionIds);
    }

    [Fact]
    public void OfferCost_extrapolates_months_without_a_published_price()
    {
        var onlyUntilMarch = Price(new DateOnly(2026, 1, 1), 10m, to: new DateOnly(2027, 3, 31));

        var cost = OfferCostCalculator.OfferCost(Plan(onlyUntilMarch), Start, 0, 0);

        Assert.Equal(120m, cost.Total);
        Assert.Equal(9, cost.ExtrapolatedMonths.Count);
        Assert.Equal(new DateOnly(2027, 4, 1), cost.ExtrapolatedMonths[0]);
    }

    [Fact]
    public void OfferCost_charges_energy_by_consumption_for_electricity()
    {
        var plan = Plan(Price(new DateOnly(2026, 1, 1), 2.5m, kwh: 0.2m));

        var cost = OfferCostCalculator.OfferCost(plan, Start, monthlyKwh: 150, switchingFee: 0);

        Assert.Equal(12 * 30m, cost.Energy);
        Assert.Equal(12 * 2.5m, cost.MonthlyFees);
        Assert.Equal(12 * 32.5m, cost.Total);
    }

    [Fact]
    public void OfferCost_adds_switching_fee_to_first_month()
    {
        var cost = OfferCostCalculator.OfferCost(Plan(Price(new DateOnly(2026, 1, 1), 10m)), Start, 0, switchingFee: 30m);

        Assert.Equal(40m, cost.Months[0].Amount);
        Assert.Equal(150m, cost.Total);
        Assert.Equal(30m, cost.SwitchingFee);
    }

    [Fact]
    public void OfferCost_rounds_each_month_and_total_matches_table()
    {
        var plan = Plan(Price(new DateOnly(2026, 1, 1), 0m, kwh: 0.1234m));

        var cost = OfferCostCalculator.OfferCost(plan, Start, monthlyKwh: 101, switchingFee: 0);

        Assert.All(cost.Months, m => Assert.Equal(12.46m, m.Amount)); // 12.4634 → 12.46
        Assert.Equal(cost.Months.Sum(m => m.Amount), cost.Total);
    }

    [Fact]
    public void OfferCost_without_prices_throws()
    {
        Assert.Throws<InvalidOperationException>(() => OfferCostCalculator.OfferCost(Plan(), Start, 0, 0));
    }

    [Theory]
    [InlineData("2027-01-01", "2027-06-30", 50, true)]   // keičiama iki sutarties pabaigos – mokestis taikomas
    [InlineData("2027-07-01", "2027-06-30", 50, false)]  // po pabaigos – netaikomas
    [InlineData("2027-01-01", null, 50, false)]          // neterminuota sutartis
    [InlineData("2027-01-01", "2027-06-30", 0, false)]   // mokesčio nėra
    public void TerminationFeeApplies_only_before_fixed_term_end(string switchDate, string? endDate, decimal fee, bool expected)
    {
        var contract = Contract(10m, end: endDate is null ? null : DateOnly.Parse(endDate), terminationFee: fee);

        Assert.Equal(expected, OfferCostCalculator.TerminationFeeApplies(contract, DateOnly.Parse(switchDate)));
    }

    [Fact]
    public void Savings_example_from_product_brief_cheaper_mobile_plan_saves_96_per_year()
    {
        // „Mobile #1 → alternative plan: −8 €/mėn.“ (README): 22 € → 14 €.
        var current = OfferCostCalculator.CurrentCost(Contract(22m), Start);
        var offer = OfferCostCalculator.OfferCost(Plan(Price(new DateOnly(2026, 1, 1), 14m)), Start, 0, 0);

        Assert.Equal(96m, current.Total - offer.Total);
    }
}
