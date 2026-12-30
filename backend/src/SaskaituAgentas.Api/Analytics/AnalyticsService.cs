using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Services;
using SaskaituAgentas.Api.Subscriptions;

namespace SaskaituAgentas.Api.Analytics;

/// <summary>Mėnesio ataskaita (NEXT-05): momentinė namų ūkio būsenos kopija mėnesio pabaigai (<see cref="MonthlyReportData"/>, JSON).</summary>
public class MonthlyReport
{
    public Guid Id { get; set; }
    public Guid HouseholdId { get; set; }
    public Household? Household { get; set; }

    /// <summary>Ataskaitos mėnuo (1-oji diena).</summary>
    public DateOnly Month { get; set; }
    public required string DataJson { get; set; }
    public DateTimeOffset GeneratedAt { get; set; }
    public DateTimeOffset? EmailedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public record CategorySpend(ContractCategory Category, int Count, decimal MonthlyCost);

public record ReportContractDate(Guid ContractId, ContractCategory Category, string Name, DateOnly Date, decimal MonthlyCost);

public record ReportOpportunity(Guid ContractId, Guid RecommendationId, ContractCategory Category, string Name, decimal Savings, int Months);

public record MonthlyReportData(
    DateOnly Month,
    string HouseholdName,
    int ContractCount,
    /// <summary>Mėnesio išlaidos pagal tą dieną galiojusias sutarčių kainas, €.</summary>
    decimal MonthlySpend,
    /// <summary>Ankstesnio mėnesio ataskaitos išlaidos (palyginimui); null – ataskaitos nėra.</summary>
    decimal? PreviousMonthlySpend,
    IReadOnlyList<CategorySpend> SpendByCategory,
    SavingsMonth Savings,
    decimal SavingsToDate,
    decimal SavingsAnnualRate,
    IReadOnlyList<SavingsAction> NewActions,
    IReadOnlyList<ReportContractDate> UpcomingRenewals,
    IReadOnlyList<ReportContractDate> DiscountsEnding,
    IReadOnlyList<ReportOpportunity> Opportunities,
    decimal SubscriptionPotentialMonthly,
    int SubscriptionInsightCount,
    decimal FeesPaidInMonth,
    decimal OutstandingInvoices);

public record MonthlyReportListItem(DateOnly Month, DateTimeOffset GeneratedAt, decimal MonthlySpend, decimal Savings);

public record SpendPoint(DateOnly Month, decimal MonthlySpend);

public record HouseholdAnalyticsResponse(
    SavingsSummary Savings,
    decimal CurrentMonthlySpend,
    IReadOnlyList<CategorySpend> SpendByCategory,
    /// <summary>Išlaidų istorija iš mėnesio ataskaitų.</summary>
    IReadOnlyList<SpendPoint> SpendHistory,
    /// <summary>Kiek sumokėta mums (apmokėtos sąskaitos), €.</summary>
    decimal FeesPaid,
    /// <summary>Grynasis naudos įvertis: sutaupyta − sumokėta mums, €.</summary>
    decimal NetBenefit);

public record AdminAnalyticsResponse(
    int Households,
    int HouseholdsWithContracts,
    /// <summary>Namų ūkiai, pateikę bent vieną keitimo užklausą (pagrindinis rodiklis: kiek leidžia veikti už juos).</summary>
    int HouseholdsActed,
    decimal ActedPercent,
    int CompletedSwitches,
    int VerifiedSwitches,
    int Cancellations,
    decimal SavingsToDate,
    decimal VerifiedSavingsToDate,
    decimal AnnualRate,
    /// <summary>Patikrinto metinio sutaupymo mediana vienam veikusiam namų ūkiui, €.</summary>
    decimal? MedianAnnualSavingsPerActingHousehold,
    decimal RevenuePaid,
    decimal RevenueOutstanding,
    IReadOnlyList<SavingsMonth> Months,
    IReadOnlyList<CategorySavings> ByCategory);

public interface IAnalyticsService
{
    Task<HouseholdAnalyticsResponse> GetHouseholdAsync(Guid householdId, CancellationToken ct = default);
    Task<IReadOnlyList<MonthlyReportListItem>> ListReportsAsync(Guid householdId, CancellationToken ct = default);
    Task<ServiceResult<MonthlyReportData>> GetReportAsync(Guid householdId, DateOnly month, CancellationToken ct = default);

    /// <summary>Einamojo mėnesio ataskaita „iki šiol“ (neišsaugoma).</summary>
    Task<MonthlyReportData> PreviewAsync(Guid householdId, CancellationToken ct = default);

    /// <summary>Sukuria praėjusio mėnesio ataskaitas visiems namų ūkiams, kurie jų dar neturi, ir išsiunčia laiškus.</summary>
    Task<int> GenerateDueReportsAsync(CancellationToken ct = default);

    Task<AdminAnalyticsResponse> GetAdminAsync(CancellationToken ct = default);
}

public class AnalyticsService(
    AppDbContext db,
    ISubscriptionService subscriptions,
    IEmailSender email,
    IOptions<AppSettings> app,
    TimeProvider clock,
    ILogger<AnalyticsService> logger) : IAnalyticsService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    public const int UpcomingDays = 60;

    public async Task<HouseholdAnalyticsResponse> GetHouseholdAsync(Guid householdId, CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var actions = await LoadActionsAsync(householdId, ct);
        var summary = SavingsLedger.Summarize(actions, today);
        var contracts = await db.Contracts.AsNoTracking().Where(c => c.HouseholdId == householdId).ToListAsync(ct);
        var reports = await db.Set<MonthlyReport>().AsNoTracking().Where(r => r.HouseholdId == householdId)
            .OrderBy(r => r.Month).Select(r => new { r.Month, r.DataJson }).ToListAsync(ct);
        var history = reports.Select(r => new SpendPoint(r.Month, Deserialize(r.DataJson).MonthlySpend)).TakeLast(12).ToList();
        var current = contracts.Sum(c => ContractPricing.MonthlyCostOn(c, today));
        history.Add(new SpendPoint(SavingsLedger.FirstOfMonth(today), current));
        var fees = await db.Set<Invoice>().Where(i => i.HouseholdId == householdId && i.Status == InvoiceStatus.Paid)
            .SumAsync(i => (decimal?)i.Total, ct) ?? 0;

        return new HouseholdAnalyticsResponse(summary, current, SpendByCategory(contracts, today), history, fees, summary.ToDate - fees);
    }

    public async Task<IReadOnlyList<MonthlyReportListItem>> ListReportsAsync(Guid householdId, CancellationToken ct = default)
    {
        var reports = await db.Set<MonthlyReport>().AsNoTracking().Where(r => r.HouseholdId == householdId)
            .OrderByDescending(r => r.Month).Take(36).ToListAsync(ct);
        return reports.Select(r =>
        {
            var data = Deserialize(r.DataJson);
            return new MonthlyReportListItem(r.Month, r.GeneratedAt, data.MonthlySpend, data.Savings.Total);
        }).ToList();
    }

    public async Task<ServiceResult<MonthlyReportData>> GetReportAsync(Guid householdId, DateOnly month, CancellationToken ct = default)
    {
        var first = SavingsLedger.FirstOfMonth(month);
        var report = await db.Set<MonthlyReport>().AsNoTracking().FirstOrDefaultAsync(r => r.HouseholdId == householdId && r.Month == first, ct);
        return report is null
            ? ServiceResult<MonthlyReportData>.Fail(ServiceError.NotFound, "Šio mėnesio ataskaitos nėra.")
            : ServiceResult<MonthlyReportData>.Ok(Deserialize(report.DataJson));
    }

    public async Task<MonthlyReportData> PreviewAsync(Guid householdId, CancellationToken ct = default) =>
        await BuildAsync(householdId, SavingsLedger.FirstOfMonth(LocalCalendar.Today(clock)), LocalCalendar.Today(clock), ct);

    public async Task<int> GenerateDueReportsAsync(CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var month = SavingsLedger.FirstOfMonth(today).AddMonths(-1);
        var monthEnd = month.AddMonths(1).AddDays(-1);
        var monthEndUtc = LocalCalendar.StartOfDayUtc(month.AddMonths(1));

        // Namų ūkiai, kurie egzistavo mėnesio pabaigoje ir turi ką rodyti (sutartys ar sutaupymai), bet dar neturi ataskaitos.
        var due = await db.Households.AsNoTracking()
            .Where(h => h.CreatedAt < monthEndUtc
                        && (db.Contracts.Any(c => c.HouseholdId == h.Id) || db.SwitchRequests.Any(r => r.HouseholdId == h.Id))
                        && !db.Set<MonthlyReport>().Any(r => r.HouseholdId == h.Id && r.Month == month))
            .Select(h => h.Id).Take(500).ToListAsync(ct);

        foreach (var householdId in due)
        {
            var data = await BuildAsync(householdId, month, monthEnd, ct);
            var report = new MonthlyReport
            {
                Id = Guid.CreateVersion7(), HouseholdId = householdId, Month = month,
                DataJson = JsonSerializer.Serialize(data, Json), GeneratedAt = clock.GetUtcNow(),
            };
            db.Add(report);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear(); // kita kopija jau sukūrė
                continue;
            }

            var recipients = await db.Users.AsNoTracking().Where(u => u.HouseholdId == householdId).Select(u => u.Email).ToListAsync(ct);
            foreach (var to in recipients)
            {
                try
                {
                    await email.SendAsync(to, $"Jūsų {month:yyyy-MM} mėnesio ataskaita", EmailBody(data), ct);
                }
                catch (Exception e)
                {
                    logger.LogWarning(e, "Nepavyko išsiųsti mėnesio ataskaitos laiško");
                }
            }
            report.EmailedAt = clock.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }
        if (due.Count > 0) logger.LogInformation("Sukurta {Count} mėnesio ataskaitų už {Month:yyyy-MM}", due.Count, month);
        return due.Count;
    }

    public async Task<AdminAnalyticsResponse> GetAdminAsync(CancellationToken ct = default)
    {
        var today = LocalCalendar.Today(clock);
        var households = await db.Households.CountAsync(ct);
        var withContracts = await db.Contracts.Select(c => c.HouseholdId).Distinct().CountAsync(ct);
        var acted = await db.SwitchRequests.Select(r => r.HouseholdId).Distinct().CountAsync(ct);
        var switches = await db.SwitchRequests.AsNoTracking().Where(r => r.Status == SwitchRequestStatus.Completed).ToListAsync(ct);
        var cancellations = await db.Set<ContractCancellation>().AsNoTracking().ToListAsync(ct);
        var actions = SavingsLedger.Actions(switches, cancellations);
        var summary = SavingsLedger.Summarize(actions, today);

        var perHousehold = switches.Where(r => r.ActualSavings is not null && r.ActualSavingsMonths > 0)
            .GroupBy(r => r.HouseholdId)
            .Select(g => g.Sum(r => r.ActualSavings!.Value / r.ActualSavingsMonths!.Value * 12)).OrderBy(v => v).ToList();
        decimal? median = perHousehold.Count == 0 ? null
            : perHousehold.Count % 2 == 1 ? perHousehold[perHousehold.Count / 2]
            : (perHousehold[perHousehold.Count / 2 - 1] + perHousehold[perHousehold.Count / 2]) / 2;

        var paid = await db.Set<Invoice>().Where(i => i.Status == InvoiceStatus.Paid).SumAsync(i => (decimal?)i.Total, ct) ?? 0;
        var outstanding = await db.Set<Invoice>().Where(i => i.Status == InvoiceStatus.Issued).SumAsync(i => (decimal?)i.Total, ct) ?? 0;

        return new AdminAnalyticsResponse(
            households, withContracts, acted, withContracts == 0 ? 0 : Math.Round(100m * acted / withContracts, 1),
            switches.Count, switches.Count(r => r.ActualSavings is not null), cancellations.Count,
            summary.ToDate, summary.VerifiedToDate, summary.AnnualRate, median is null ? null : Math.Round(median.Value, 2),
            paid, outstanding, summary.Months, summary.ByCategory);
    }

    // ---------- Ataskaitos sudarymas ----------

    private async Task<MonthlyReportData> BuildAsync(Guid householdId, DateOnly month, DateOnly asOf, CancellationToken ct)
    {
        var household = await db.Households.AsNoTracking().FirstAsync(h => h.Id == householdId, ct);
        var contracts = await db.Contracts.AsNoTracking().Where(c => c.HouseholdId == householdId).ToListAsync(ct);
        var actions = await LoadActionsAsync(householdId, ct);
        var summary = SavingsLedger.Summarize(actions, asOf);
        var spend = contracts.Sum(c => ContractPricing.MonthlyCostOn(c, asOf));

        var previous = await db.Set<MonthlyReport>().AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.Month == month.AddMonths(-1)).Select(r => r.DataJson).FirstOrDefaultAsync(ct);

        var horizon = asOf.AddDays(UpcomingDays);
        string Name(Contract c) => c.PlanName is { Length: > 0 } p ? $"{c.ProviderName} {p}" : c.ProviderName;
        var renewals = contracts.Where(c => c.EndDate is { } end && end >= asOf && end <= horizon)
            .OrderBy(c => c.EndDate).Select(c => new ReportContractDate(c.Id, c.Category, Name(c), c.EndDate!.Value, ContractPricing.MonthlyCostOn(c, asOf))).ToList();
        var discounts = contracts.Where(c => c.DiscountEndDate is { } end && end >= asOf && end <= horizon)
            .OrderBy(c => c.DiscountEndDate).Select(c => new ReportContractDate(c.Id, c.Category, Name(c), c.DiscountEndDate!.Value,
                c.MonthlyCostAfterDiscount ?? c.MonthlyCost)).ToList();

        // Galimybės: naujausias kiekvienos sutarties palyginimas per 90 d. su teigiamu sutaupymu.
        var since = LocalCalendar.StartOfDayUtc(asOf.AddDays(-90));
        var recs = await db.Recommendations.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.Status == RecommendationStatus.Sent && r.CreatedAt >= since && r.BestSavings > 0)
            .OrderByDescending(r => r.CreatedAt).ToListAsync(ct);
        var byContract = contracts.ToDictionary(c => c.Id);
        var opportunities = recs.GroupBy(r => r.ContractId).Select(g => g.First())
            .Where(r => byContract.ContainsKey(r.ContractId))
            .Select(r => new ReportOpportunity(r.ContractId, r.Id, r.Category, Name(byContract[r.ContractId]), r.BestSavings!.Value, r.Months))
            .OrderByDescending(o => o.Savings).Take(5).ToList();

        var catalog = await subscriptions.LoadCatalogAsync(asOf, ct);
        var subAnalysis = SubscriptionAnalyzer.Analyze(contracts, catalog, asOf);

        var monthStartUtc = LocalCalendar.StartOfDayUtc(month);
        var monthEndUtc = LocalCalendar.StartOfDayUtc(month.AddMonths(1));
        var fees = await db.Set<Invoice>().Where(i => i.HouseholdId == householdId && i.Status == InvoiceStatus.Paid
                                                      && i.PaidAt >= monthStartUtc && i.PaidAt < monthEndUtc).SumAsync(i => (decimal?)i.Total, ct) ?? 0;
        var outstanding = await db.Set<Invoice>().Where(i => i.HouseholdId == householdId && i.Status == InvoiceStatus.Issued)
            .SumAsync(i => (decimal?)i.Total, ct) ?? 0;

        return new MonthlyReportData(
            month, household.Name, contracts.Count, spend, previous is null ? null : Deserialize(previous).MonthlySpend,
            SpendByCategory(contracts, asOf), SavingsLedger.ForMonth(actions, month), summary.ToDate, summary.AnnualRate,
            actions.Where(a => a.StartMonth == month || (a.StartMonth == month.AddMonths(1) && a.Type == SavingsActionType.Cancellation)).ToList(),
            renewals, discounts, opportunities, subAnalysis.PotentialMonthlySaving, subAnalysis.Insights.Count, fees, outstanding);
    }

    private async Task<IReadOnlyList<SavingsAction>> LoadActionsAsync(Guid householdId, CancellationToken ct)
    {
        var switches = await db.SwitchRequests.AsNoTracking()
            .Where(r => r.HouseholdId == householdId && r.Status == SwitchRequestStatus.Completed).ToListAsync(ct);
        var cancellations = await db.Set<ContractCancellation>().AsNoTracking().Where(c => c.HouseholdId == householdId).ToListAsync(ct);
        return SavingsLedger.Actions(switches, cancellations);
    }

    private static IReadOnlyList<CategorySpend> SpendByCategory(IEnumerable<Contract> contracts, DateOnly date) =>
        contracts.GroupBy(c => c.Category)
            .Select(g => new CategorySpend(g.Key, g.Count(), g.Sum(c => ContractPricing.MonthlyCostOn(c, date))))
            .OrderByDescending(c => c.MonthlyCost).ToList();

    private static MonthlyReportData Deserialize(string json) => JsonSerializer.Deserialize<MonthlyReportData>(json, Json)!;

    private string EmailBody(MonthlyReportData d)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Sveiki,").AppendLine();
        sb.AppendLine($"{d.Month:yyyy-MM} namų ūkio „{d.HouseholdName}“ suvestinė:");
        sb.AppendLine($"• Mėnesio išlaidos sutartims: {LtFormat.Eur(d.MonthlySpend)}" +
                      (d.PreviousMonthlySpend is { } prev ? $" (prieš mėnesį {LtFormat.Eur(prev)})" : ""));
        sb.AppendLine($"• Sutaupyta šį mėnesį: {LtFormat.Eur(d.Savings.Total)}, iš viso: {LtFormat.Eur(d.SavingsToDate)}");
        if (d.UpcomingRenewals.Count > 0)
            sb.AppendLine($"• Baigiasi sutartys ({d.UpcomingRenewals.Count}): " + string.Join(", ", d.UpcomingRenewals.Select(r => $"{r.Name} {r.Date:yyyy-MM-dd}")));
        if (d.DiscountsEnding.Count > 0)
            sb.AppendLine($"• Baigiasi nuolaidos ({d.DiscountsEnding.Count}): " + string.Join(", ", d.DiscountsEnding.Select(r => $"{r.Name} {r.Date:yyyy-MM-dd}")));
        if (d.Opportunities.Count > 0)
            sb.AppendLine($"• Galimas sutaupymas keičiant teikėją: iki {LtFormat.Eur(d.Opportunities.Sum(o => o.Savings))} per metus");
        if (d.SubscriptionPotentialMonthly > 0)
            sb.AppendLine($"• Prenumeratos: galite sutaupyti apie {LtFormat.Eur(d.SubscriptionPotentialMonthly)} per mėnesį");
        sb.AppendLine().AppendLine($"Visa ataskaita: {app.Value.Link($"reports/{d.Month:yyyy-MM}")}");
        return sb.ToString();
    }
}

/// <summary>Kasdien tikrina, ar sukurtos praėjusio mėnesio ataskaitos.</summary>
public class MonthlyReportWorker(IServiceScopeFactory scopes, TimeProvider clock, IConfiguration config, ILogger<MonthlyReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("Reports:WorkerEnabled", true)) return;
        try { await Task.Delay(TimeSpan.FromMinutes(5), clock, stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(6), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IAnalyticsService>().GenerateDueReportsAsync(stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Mėnesio ataskaitų kūrimas nepavyko");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
