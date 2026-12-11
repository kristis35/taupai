using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;

namespace SaskaituAgentas.Api.Tests.Unit;

public class OfferEligibilityTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);
    private static readonly Provider Bite = new() { Id = Guid.NewGuid(), Name = "Bitė", IsActive = true };
    private static readonly Provider Telia = new() { Id = Guid.NewGuid(), Name = "Telia", IsActive = true };

    private static ServicePlan Plan(Provider provider, ContractCategory category = ContractCategory.Mobile, Action<ServicePlan>? configure = null)
    {
        var plan = new ServicePlan
        {
            Id = Guid.NewGuid(),
            ProviderId = provider.Id,
            Provider = provider,
            Category = category,
            Name = "Neribotas",
            SourceUrl = "https://example.lt",
            PriceVersions =
            [
                new PlanPriceVersion { Id = Guid.NewGuid(), ValidFrom = new DateOnly(2026, 1, 1), MonthlyFee = 10, SourceUrl = "https://example.lt" },
            ],
        };
        configure?.Invoke(plan);
        return plan;
    }

    private static Contract Current(ContractCategory category = ContractCategory.Mobile) => new()
    {
        Id = Guid.NewGuid(),
        Category = category,
        ProviderId = Telia.Id,
        ProviderName = "Telia",
        PlanName = "Senas",
        MonthlyCost = 20,
    };

    private static EligibilityNeeds Needs(decimal? minGb = null, bool unlimited = false, int? minMbps = null, int? maxTerm = null,
        decimal kwh = 150, params ElectricityPricing[] pricing) => new(kwh, minGb, unlimited, minMbps, maxTerm, pricing);

    private static readonly Household Home = new() { Id = Guid.NewGuid(), Name = "Namai", City = "Vilnius" };

    [Fact]
    public void Plan_from_another_provider_matching_needs_is_eligible()
    {
        var result = OfferEligibility.Check(Plan(Bite, configure: p => p.DataUnlimited = true), Current(), Home, Needs(unlimited: true), Today);

        Assert.True(result.IsEligible);
        Assert.Empty(result.Reasons);
    }

    [Fact]
    public void Current_plan_is_excluded()
    {
        var plan = Plan(Telia, configure: p => p.Name = "senas ");

        var result = OfferEligibility.Check(plan, Current(), Home, Needs(), Today);

        Assert.False(result.IsEligible);
        Assert.Contains("Tai jūsų dabartinis planas.", result.Reasons);
    }

    [Fact]
    public void New_customers_only_offer_is_excluded_for_existing_customer()
    {
        var result = OfferEligibility.Check(Plan(Telia, configure: p => { p.Name = "Kitas"; p.NewCustomersOnly = true; }),
            Current(), Home, Needs(), Today);

        Assert.Contains("Pasiūlymas tik naujiems teikėjo klientams.", result.Reasons);
    }

    [Fact]
    public void Too_little_data_is_excluded_with_reason()
    {
        var result = OfferEligibility.Check(Plan(Bite, configure: p => p.DataGb = 5), Current(), Home, Needs(minGb: 20), Today);

        Assert.False(result.IsEligible);
        Assert.Contains(result.Reasons, r => r.StartsWith("Per mažai duomenų"));
    }

    [Fact]
    public void Region_mismatch_is_excluded_and_unknown_city_only_warns()
    {
        var plan = Plan(Bite, configure: p => p.Regions = ["Kaunas"]);

        Assert.False(OfferEligibility.Check(plan, Current(), Home, Needs(), Today).IsEligible);

        var noCity = OfferEligibility.Check(plan, Current(), new Household { Name = "X" }, Needs(), Today);
        Assert.True(noCity.IsEligible);
        Assert.NotEmpty(noCity.Warnings);
    }

    [Fact]
    public void Expired_or_future_offers_are_excluded()
    {
        var expired = Plan(Bite, configure: p => p.AvailableUntil = Today.AddDays(-1));
        var future = Plan(Bite, configure: p => p.AvailableFrom = Today.AddDays(5));

        Assert.False(OfferEligibility.Check(expired, Current(), Home, Needs(), Today).IsEligible);
        Assert.False(OfferEligibility.Check(future, Current(), Home, Needs(), Today).IsEligible);
    }

    [Fact]
    public void Contract_term_longer_than_wanted_is_excluded()
    {
        var plan = Plan(Bite, configure: p => p.ContractTermMonths = 24);

        var result = OfferEligibility.Check(plan, Current(), Home, Needs(maxTerm: 0), Today);

        Assert.Contains(result.Reasons, r => r.Contains("be įsipareigojimo"));
    }

    [Fact]
    public void Electricity_annual_consumption_limit_and_pricing_type_are_checked()
    {
        var plan = Plan(Bite, ContractCategory.Electricity, p =>
        {
            p.MaxAnnualConsumptionKwh = 1000;
            p.ElectricityPricing = ElectricityPricing.Exchange;
        });
        var current = Current(ContractCategory.Electricity);

        var result = OfferEligibility.Check(plan, current, Home, Needs(kwh: 150, pricing: ElectricityPricing.Fixed), Today);

        Assert.Equal(2, result.Reasons.Count);
    }

    [Fact]
    public void Internet_speed_below_minimum_is_excluded_unknown_speed_warns()
    {
        var slow = Plan(Bite, ContractCategory.Internet, p => p.DownloadMbps = 100);
        var unknown = Plan(Bite, ContractCategory.Internet);
        var current = Current(ContractCategory.Internet);

        Assert.False(OfferEligibility.Check(slow, current, Home, Needs(minMbps: 300), Today).IsEligible);
        var result = OfferEligibility.Check(unknown, current, Home, Needs(minMbps: 300), Today);
        Assert.True(result.IsEligible);
        Assert.Contains("Interneto sparta nenurodyta.", result.Warnings);
    }

    [Fact]
    public void Plan_without_prices_or_from_other_category_is_excluded()
    {
        Assert.False(OfferEligibility.Check(Plan(Bite, configure: p => p.PriceVersions = []), Current(), Home, Needs(), Today).IsEligible);
        Assert.False(OfferEligibility.Check(Plan(Bite, ContractCategory.Internet), Current(), Home, Needs(), Today).IsEligible);
    }
}
