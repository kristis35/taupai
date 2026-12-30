using SaskaituAgentas.Api.Analytics;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.PriceSources;

namespace SaskaituAgentas.Api.Tests.Unit;

public class RobotsTxtTests
{
    private const string Robots = """
        User-agent: *
        Disallow: /private/
        Allow: /private/public-prices.json

        User-agent: SaskaituAgentasBot
        Disallow: /api/
        Allow: /api/prices$
        """;

    [Theory]
    [InlineData("SaskaituAgentasBot", "/api/prices", true)]
    [InlineData("SaskaituAgentasBot", "/api/prices/2026", false)]
    [InlineData("SaskaituAgentasBot", "/private/x", true)] // mūsų grupė nedraudžia /private/
    [InlineData("KitasBot", "/private/x", false)]
    [InlineData("KitasBot", "/private/public-prices.json", true)]
    [InlineData("KitasBot", "/api/prices/2026", true)]
    public void Uses_specific_group_and_longest_match(string bot, string path, bool allowed) =>
        Assert.Equal(allowed, RobotsTxt.IsAllowed(Robots, bot, path));

    [Fact]
    public void Disallow_all_blocks_everything() =>
        Assert.False(RobotsTxt.IsAllowed("User-agent: *\nDisallow: /", "SaskaituAgentasBot", "/api/nps/price"));

    [Fact]
    public void Wildcards_are_supported() =>
        Assert.False(RobotsTxt.IsAllowed("User-agent: *\nDisallow: /*.csv$", "Bot", "/files/prices.csv"));
}

public class PriceFeedParserTests
{
    [Fact]
    public void Parses_entsoe_curve_and_fills_skipped_positions()
    {
        const string xml = """
            <Publication_MarketDocument xmlns="urn:iec62325.351:tc57wg16:451-3:publicationdocument:7:3">
              <TimeSeries><Period>
                <timeInterval><start>2026-11-30T22:00Z</start><end>2026-12-01T02:00Z</end></timeInterval>
                <resolution>PT60M</resolution>
                <Point><position>1</position><price.amount>100.5</price.amount></Point>
                <Point><position>3</position><price.amount>80</price.amount></Point>
              </Period></TimeSeries>
            </Publication_MarketDocument>
            """;
        var points = PriceFeedParsers.ParseEntsoe(xml);
        Assert.Equal([100.5m, 100.5m, 80m, 80m], points.Select(p => p.PriceEurMwh));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 1, 0, 0, TimeSpan.Zero), points[^1].Start);
    }

    [Fact]
    public void No_data_acknowledgement_is_empty()
    {
        const string xml = "<Acknowledgement_MarketDocument><Reason><code>999</code><text>No matching data found for Data item</text></Reason></Acknowledgement_MarketDocument>";
        Assert.Empty(PriceFeedParsers.ParseEntsoe(xml));
    }

    [Fact]
    public void Parses_csv_with_semicolons_and_reports_bad_rows()
    {
        var result = PriceFeedParsers.ParseCsv("id;name;validFrom;monthlyFee\nm1;\"Planas; S\";2027-01-01;9.99\nm2;Blogas;2027-13-01;5\n");
        var item = Assert.Single(result.Items);
        Assert.Equal("Planas; S", item.Name);
        Assert.Equal(9.99m, item.MonthlyFee);
        Assert.Single(result.Warnings);
    }
}

public class SavingsLedgerTests
{
    [Fact]
    public void Verified_savings_override_estimate_and_count_only_elapsed_months()
    {
        var switchRequest = new SwitchRequest
        {
            Id = Guid.NewGuid(), Status = SwitchRequestStatus.Completed, Category = ContractCategory.Mobile,
            CurrentProviderName = "A", NewProviderName = "B", NewPlanName = "C", SummaryJson = "{}",
            SwitchDate = new DateOnly(2026, 9, 15), Months = 12, Savings = 120,
            CompletedAt = new DateTimeOffset(2026, 9, 20, 10, 0, 0, TimeSpan.Zero),
            ActualSavings = 30, ActualSavingsMonths = 3,
        };
        var cancellation = new ContractCancellation
        {
            Id = Guid.NewGuid(), Category = ContractCategory.Subscription, ProviderName = "Netflix", MonthlyCost = 10.99m,
            CancelledOn = new DateOnly(2026, 11, 3),
        };
        var actions = SavingsLedger.Actions([switchRequest], [cancellation]);
        var summary = SavingsLedger.Summarize(actions, new DateOnly(2026, 12, 14));

        Assert.Equal(40m, summary.VerifiedToDate); // rugsėjis–gruodis, 10 €/mėn.
        Assert.Equal(10.99m, summary.SelfReportedToDate); // tik gruodis
        Assert.Equal((10m + 10.99m) * 12, summary.AnnualRate);
        Assert.Equal(new DateOnly(2026, 9, 1), summary.Months[0].Month);
    }
}
