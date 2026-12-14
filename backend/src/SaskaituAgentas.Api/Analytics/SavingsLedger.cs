using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;

namespace SaskaituAgentas.Api.Analytics;

public enum SavingsActionType
{
    /// <summary>Užbaigtas teikėjo keitimas („Sutvarkyk už mane“).</summary>
    Switch,

    /// <summary>Vartotojo pažymėtas sutarties / prenumeratos atsisakymas.</summary>
    Cancellation,
}

/// <summary>
/// Patikimumas: <see cref="Verified"/> – administratorius užfiksavo faktinį sutaupymą (pagal naujas sąskaitas);
/// <see cref="Estimated"/> – pagal patvirtintą keitimo suvestinę; <see cref="SelfReported"/> – vartotojo nurodytas atsisakymas.
/// </summary>
public enum SavingsConfidence
{
    Verified,
    Estimated,
    SelfReported,
}

/// <summary>Vienas sutaupymą duodantis veiksmas ir jo mėnesio sutaupymas.</summary>
public record SavingsAction(
    SavingsActionType Type,
    Guid Id,
    ContractCategory Category,
    string Title,
    /// <summary>Pirmasis mėnuo, kurį sutaupoma (mėnesio 1-oji).</summary>
    DateOnly StartMonth,
    /// <summary>Kiek mėnesių skaičiuojama (palyginimo laikotarpis, numatytai 12).</summary>
    int Months,
    decimal MonthlySaving,
    SavingsConfidence Confidence);

public record SavingsMonth(DateOnly Month, decimal Verified, decimal Estimated, decimal SelfReported)
{
    public decimal Total => Verified + Estimated + SelfReported;
}

public record CategorySavings(ContractCategory Category, decimal ToDate, decimal AnnualRate);

public record SavingsSummary(
    /// <summary>Jau sutaupyta (iki einamojo mėnesio imtinai), €.</summary>
    decimal ToDate,
    decimal VerifiedToDate,
    decimal EstimatedToDate,
    decimal SelfReportedToDate,
    /// <summary>Dabartinis sutaupymo tempas per metus (aktyvių veiksmų mėnesio sutaupymas × 12), €.</summary>
    decimal AnnualRate,
    /// <summary>Kiek dar bus sutaupyta per likusius veiksmų laikotarpius, €.</summary>
    decimal Remaining,
    IReadOnlyList<SavingsMonth> Months,
    IReadOnlyList<CategorySavings> ByCategory,
    IReadOnlyList<SavingsAction> Actions);

/// <summary>
/// Realių sutaupymų skaičiavimas (NEXT-05). Kiekvienas veiksmas taupo pastovią sumą per mėnesį savo laikotarpiu
/// (keitimui – palyginimo laikotarpis, atsisakymui – 12 mėn.). Faktinis (patikrintas) sutaupymas turi pirmenybę prieš įvertį.
/// </summary>
public static class SavingsLedger
{
    public const int CancellationMonths = 12;

    public static IReadOnlyList<SavingsAction> Actions(IEnumerable<SwitchRequest> switches, IEnumerable<ContractCancellation> cancellations)
    {
        var list = new List<SavingsAction>();
        foreach (var r in switches.Where(r => r.Status == SwitchRequestStatus.Completed && r.CompletedAt is not null))
        {
            var completed = LocalCalendar.DateOf(r.CompletedAt!.Value);
            var start = FirstOfMonth(r.SwitchDate > completed ? r.SwitchDate : completed);
            var months = r.Months > 0 ? r.Months : OfferCostCalculator.DefaultMonths;
            var (monthly, confidence) = r.ActualSavings is { } actual && r.ActualSavingsMonths is { } m and > 0
                ? (actual / m, SavingsConfidence.Verified)
                : (r.Savings / months, SavingsConfidence.Estimated);
            list.Add(new SavingsAction(SavingsActionType.Switch, r.Id, r.Category,
                $"{r.CurrentProviderName} → {r.NewProviderName} {r.NewPlanName}", start, months, Round(monthly), confidence));
        }
        foreach (var c in cancellations)
        {
            list.Add(new SavingsAction(SavingsActionType.Cancellation, c.Id, c.Category,
                $"Atsisakyta: {c.ProviderName}{(c.PlanName is { } p ? " " + p : "")}", FirstOfMonth(c.CancelledOn).AddMonths(1),
                CancellationMonths, c.MonthlyCost, SavingsConfidence.SelfReported));
        }
        return list.OrderBy(a => a.StartMonth).ToList();
    }

    public static SavingsSummary Summarize(IReadOnlyList<SavingsAction> actions, DateOnly today, int historyMonths = 12)
    {
        var current = FirstOfMonth(today);
        var first = actions.Count == 0 ? current : actions.Min(a => a.StartMonth);
        if (first < current.AddMonths(-(historyMonths - 1))) first = current.AddMonths(-(historyMonths - 1));
        if (first > current) first = current;

        var months = new List<SavingsMonth>();
        for (var m = first; m <= current; m = m.AddMonths(1))
        {
            var active = actions.Where(a => IsActive(a, m)).ToList();
            months.Add(new SavingsMonth(m,
                Sum(active, SavingsConfidence.Verified), Sum(active, SavingsConfidence.Estimated), Sum(active, SavingsConfidence.SelfReported)));
        }

        decimal ToDate(SavingsAction a) => a.MonthlySaving * MonthsElapsed(a, current);
        var toDate = actions.Sum(ToDate);
        var annualRate = actions.Where(a => IsActive(a, current)).Sum(a => a.MonthlySaving) * 12;
        var remaining = actions.Sum(a => a.MonthlySaving * Math.Max(0, a.Months - MonthsElapsed(a, current)));

        return new SavingsSummary(
            Round(toDate),
            Round(actions.Where(a => a.Confidence == SavingsConfidence.Verified).Sum(ToDate)),
            Round(actions.Where(a => a.Confidence == SavingsConfidence.Estimated).Sum(ToDate)),
            Round(actions.Where(a => a.Confidence == SavingsConfidence.SelfReported).Sum(ToDate)),
            Round(annualRate), Round(remaining), months,
            actions.GroupBy(a => a.Category).Select(g => new CategorySavings(g.Key, Round(g.Sum(ToDate)),
                Round(g.Where(a => IsActive(a, current)).Sum(a => a.MonthlySaving) * 12))).OrderByDescending(c => c.ToDate).ToList(),
            actions);
    }

    /// <summary>Sutaupyta per nurodytą mėnesį.</summary>
    public static SavingsMonth ForMonth(IReadOnlyList<SavingsAction> actions, DateOnly month)
    {
        var active = actions.Where(a => IsActive(a, FirstOfMonth(month))).ToList();
        return new SavingsMonth(FirstOfMonth(month), Sum(active, SavingsConfidence.Verified), Sum(active, SavingsConfidence.Estimated),
            Sum(active, SavingsConfidence.SelfReported));
    }

    /// <summary>Kiek mėnesių iki <paramref name="month"/> imtinai veiksmas jau taupė.</summary>
    public static int MonthsElapsed(SavingsAction a, DateOnly month)
    {
        var diff = (month.Year - a.StartMonth.Year) * 12 + month.Month - a.StartMonth.Month + 1;
        return Math.Clamp(diff, 0, a.Months);
    }

    private static bool IsActive(SavingsAction a, DateOnly month) => month >= a.StartMonth && month < a.StartMonth.AddMonths(a.Months);

    private static decimal Sum(IEnumerable<SavingsAction> actions, SavingsConfidence confidence) =>
        Round(actions.Where(a => a.Confidence == confidence).Sum(a => a.MonthlySaving));

    public static DateOnly FirstOfMonth(DateOnly d) => new(d.Year, d.Month, 1);
    private static decimal Round(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
