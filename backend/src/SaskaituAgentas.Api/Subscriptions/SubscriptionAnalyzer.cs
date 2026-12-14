using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Subscriptions;

public enum InsightType
{
    /// <summary>Nenaudojama – atsisakyti.</summary>
    Unused,

    /// <summary>Naudojama retai – apsvarstyti atsisakymą arba užsisakyti tik tada, kai reikia.</summary>
    RarelyUsed,

    /// <summary>Kelios tos pačios rūšies paslaugos (pvz. dvi muzikos prenumeratos).</summary>
    Overlap,

    /// <summary>Keli to paties teikėjo individualūs planai – pigiau šeimos planas.</summary>
    FamilyPlan,

    /// <summary>Tas pats teikėjas siūlo pigesnį metinį atsiskaitymą.</summary>
    AnnualBilling,

    /// <summary>To paties teikėjo pigesnis planas.</summary>
    CheaperPlan,

    /// <summary>TV paketas pigiau pas jūsų interneto teikėją.</summary>
    TvBundle,
}

/// <summary>Viena įžvalga su įvertintu sutaupymu.</summary>
public record SubscriptionInsight(
    InsightType Type,
    string Title,
    string Description,
    IReadOnlyList<Guid> ContractIds,
    decimal MonthlySaving,
    /// <summary>Katalogo planas, į kurį siūloma pereiti (jei yra).</summary>
    Guid? PlanId,
    string? PlanName,
    string? PlanProviderName,
    string? SourceUrl)
{
    public decimal AnnualSaving => Math.Round(MonthlySaving * 12, 2);
}

public record SubscriptionKindTotal(SubscriptionKind Kind, int Count, decimal MonthlyCost);

public record SubscriptionAnalysis(
    int ContractCount,
    decimal MonthlyTotal,
    decimal AnnualTotal,
    IReadOnlyList<SubscriptionKindTotal> ByKind,
    IReadOnlyList<SubscriptionInsight> Insights,
    /// <summary>Galimas sutaupymas per mėnesį, kiekvieną sutartį skaičiuojant vieną kartą (ne įžvalgų suma).</summary>
    decimal PotentialMonthlySaving,
    /// <summary>Sutartys, kurių naudojimas nenurodytas – be jo nenaudojamų paslaugų rasti negalima.</summary>
    int UsageUnknownCount);

/// <summary>Katalogo planas su šiandienos kaina (mėnesio ekvivalentu).</summary>
public record CatalogSubscriptionPlan(ServicePlan Plan, decimal MonthlyPrice);

/// <summary>
/// TV ir prenumeratų analizė (NEXT-03): nenaudojamos ir persidengiančios paslaugos, šeimos ir metiniai planai,
/// pigesni to paties teikėjo planai ir TV paketai pas interneto teikėją. Grynai skaičiavimas – be DB.
/// </summary>
public static class SubscriptionAnalyzer
{
    /// <summary>Rūšys, kuriose dvi paslaugos dažniausiai dubliuojasi.</summary>
    private static readonly HashSet<SubscriptionKind> OverlapKinds =
        [SubscriptionKind.VideoStreaming, SubscriptionKind.Music, SubscriptionKind.Cloud, SubscriptionKind.TvPackage, SubscriptionKind.Sports];

    public static SubscriptionAnalysis Analyze(
        IReadOnlyList<Contract> contracts, IReadOnlyList<CatalogSubscriptionPlan> catalog, DateOnly today)
    {
        var subs = contracts.Where(c => c.Category is ContractCategory.Tv or ContractCategory.Subscription).ToList();
        decimal Cost(Contract c) => ContractPricing.MonthlyCostOn(c, today);
        var insights = new List<SubscriptionInsight>();

        // 1. Nenaudojamos / retai naudojamos
        foreach (var c in subs.Where(c => c.Usage is UsageFrequency.Never or UsageFrequency.Rarely))
        {
            var never = c.Usage == UsageFrequency.Never;
            insights.Add(new SubscriptionInsight(
                never ? InsightType.Unused : InsightType.RarelyUsed,
                never ? $"{Name(c)} – nenaudojate" : $"{Name(c)} – naudojate retai",
                never
                    ? $"Pažymėjote, kad šios paslaugos nenaudojate. Atsisakę sutaupytumėte {LtFormat.Eur(Cost(c))} per mėnesį."
                    : "Naudojate kelis kartus per metus. Dažnai pigiau atsisakyti ir užsisakyti vienam mėnesiui tik tada, kai reikia.",
                [c.Id], Cost(c), null, null, null, null));
        }

        // 2. Persidengiančios paslaugos: paliekama dažniausiai naudojama (lygiu atveju – brangiausia, nes tikriausiai pagrindinė).
        foreach (var group in subs.Where(c => c.SubscriptionKind is { } k && OverlapKinds.Contains(k) && c.Usage != UsageFrequency.Never)
                     .GroupBy(c => c.SubscriptionKind!.Value).Where(g => g.Count() >= 2))
        {
            var ordered = group.OrderBy(c => UsageRank(c.Usage)).ThenByDescending(Cost).ToList();
            var keep = ordered[0];
            var others = ordered.Skip(1).ToList();
            // To paties teikėjo kelios sutartys – tai šeimos plano atvejis, ne persidengimas.
            if (others.All(o => SameProvider(o, keep))) continue;
            others = others.Where(o => !SameProvider(o, keep)).ToList();
            insights.Add(new SubscriptionInsight(
                InsightType.Overlap,
                $"{KindName(group.Key)}: {group.Count()} paslaugos",
                $"Turite kelias panašias paslaugas ({string.Join(", ", group.Select(Name))}). Palikę tik {Name(keep)} sutaupytumėte "
                + $"{LtFormat.Eur(others.Sum(Cost))} per mėnesį. Daug kas jas keičia pakaitomis – vieną mėnesį vieną, kitą – kitą.",
                others.Select(o => o.Id).ToList(), others.Sum(Cost), null, null, null, null));
        }

        // 3. Šeimos planas: keli to paties teikėjo individualūs planai.
        foreach (var group in subs.Where(c => c.Category == ContractCategory.Subscription)
                     .GroupBy(c => ProviderKey(c)).Where(g => g.Count() >= 2))
        {
            var current = group.Sum(Cost);
            var family = catalog
                .Where(p => ProviderKey(p.Plan) == group.Key && (p.Plan.MaxUsers ?? 1) >= group.Count() && p.MonthlyPrice < current)
                .OrderBy(p => p.MonthlyPrice).FirstOrDefault();
            if (family is null) continue;
            insights.Add(new SubscriptionInsight(
                InsightType.FamilyPlan,
                $"{group.First().ProviderName}: šeimos planas pigesnis",
                $"Mokate už {group.Count()} atskirus planus ({LtFormat.Eur(current)} per mėn.). Planas „{family.Plan.Name}“ "
                + $"({family.Plan.MaxUsers} asm.) kainuoja {LtFormat.Eur(family.MonthlyPrice)} per mėn.",
                group.Select(c => c.Id).ToList(), current - family.MonthlyPrice,
                family.Plan.Id, family.Plan.Name, family.Plan.Provider?.Name, family.Plan.SourceUrl));
        }

        foreach (var c in subs)
        {
            var cost = Cost(c);
            var sameProvider = catalog.Where(p => ProviderKey(p.Plan) == ProviderKey(c) && p.Plan.Category == c.Category).ToList();
            if (sameProvider.Count == 0) continue;
            var currentPlan = c.PlanName is { } name
                ? sameProvider.FirstOrDefault(p => string.Equals(p.Plan.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))
                : null;

            // 4. Metinis atsiskaitymas: tas pats planas (pavadinimo pradžia) su metiniu mokėjimu pigiau.
            if (c.BillingCycle == BillingCycle.Monthly)
            {
                var annual = sameProvider
                    .Where(p => p.Plan.BillingCycle == BillingCycle.Annual && (p.Plan.MaxUsers ?? 1) >= (currentPlan?.Plan.MaxUsers ?? 1)
                                && (currentPlan is null || NameStem(p.Plan.Name) == NameStem(currentPlan.Plan.Name))
                                && p.MonthlyPrice < cost - 0.01m)
                    .OrderBy(p => p.MonthlyPrice).FirstOrDefault();
                if (annual is not null)
                    insights.Add(new SubscriptionInsight(
                        InsightType.AnnualBilling,
                        $"{Name(c)}: metinis mokėjimas pigesnis",
                        $"Mokant už metus „{annual.Plan.Name}“ kainuoja {LtFormat.Eur(annual.MonthlyPrice * 12)} per metus "
                        + $"({LtFormat.Eur(annual.MonthlyPrice)} per mėn.), o dabar mokate {LtFormat.Eur(cost)} per mėn. Verta, jei paslauga naudojatės nuolat.",
                        [c.Id], cost - annual.MonthlyPrice, annual.Plan.Id, annual.Plan.Name, annual.Plan.Provider?.Name, annual.Plan.SourceUrl));
            }

            // 5. Pigesnis to paties teikėjo planas (mažiausiai tiek pat naudotojų, mėnesinis atsiskaitymas).
            if (currentPlan is not null && c.Usage is not (UsageFrequency.Never or UsageFrequency.Rarely))
            {
                var cheaper = sameProvider
                    .Where(p => p.Plan.Id != currentPlan.Plan.Id && p.Plan.BillingCycle == BillingCycle.Monthly
                                && (p.Plan.MaxUsers ?? 1) >= (currentPlan.Plan.MaxUsers ?? 1) && p.MonthlyPrice < cost - 0.01m)
                    .OrderBy(p => p.MonthlyPrice).FirstOrDefault();
                if (cheaper is not null)
                    insights.Add(new SubscriptionInsight(
                        InsightType.CheaperPlan,
                        $"{Name(c)}: pigesnis planas",
                        $"„{cheaper.Plan.Name}“ kainuoja {LtFormat.Eur(cheaper.MonthlyPrice)} per mėn. "
                        + (cheaper.Plan.Description is { Length: > 0 } d ? $"({d}) " : "")
                        + "Patikrinkite, ar jo galimybių (kokybės, reklamų, įrenginių skaičiaus) jums pakanka.",
                        [c.Id], cost - cheaper.MonthlyPrice, cheaper.Plan.Id, cheaper.Plan.Name, cheaper.Plan.Provider?.Name, cheaper.Plan.SourceUrl));
            }
        }

        // 6. TV paketas pas interneto teikėją (dažnai pigiau kartu).
        var internetProviders = contracts.Where(c => c.Category == ContractCategory.Internet).Select(ProviderKey).ToHashSet();
        foreach (var tv in subs.Where(c => c.Category == ContractCategory.Tv && !internetProviders.Contains(ProviderKey(c))))
        {
            var bundle = catalog.Where(p => p.Plan.Category == ContractCategory.Tv && internetProviders.Contains(ProviderKey(p.Plan))
                                            && p.MonthlyPrice < Cost(tv) - 0.01m)
                .OrderBy(p => p.MonthlyPrice).FirstOrDefault();
            if (bundle is null) continue;
            insights.Add(new SubscriptionInsight(
                InsightType.TvBundle,
                $"TV pigiau pas {bundle.Plan.Provider?.Name}",
                $"Jūsų internetas – iš {bundle.Plan.Provider?.Name}, o TV – iš {tv.ProviderName}. Jų TV planas „{bundle.Plan.Name}“ "
                + $"kainuoja {LtFormat.Eur(bundle.MonthlyPrice)} per mėn. Palyginkite kanalų sąrašus.",
                [tv.Id], Cost(tv) - bundle.MonthlyPrice, bundle.Plan.Id, bundle.Plan.Name, bundle.Plan.Provider?.Name, bundle.Plan.SourceUrl));
        }

        var ordered2 = insights.Where(i => i.MonthlySaving > 0)
            .Select(i => i with { MonthlySaving = Math.Round(i.MonthlySaving, 2) })
            .OrderByDescending(i => i.MonthlySaving).ToList();

        // Galimas sutaupymas: kiekviena sutartis – vieną kartą (imama didžiausio sutaupymo įžvalga).
        var counted = new HashSet<Guid>();
        decimal potential = 0;
        foreach (var insight in ordered2)
        {
            if (insight.ContractIds.Any(counted.Contains)) continue;
            potential += insight.MonthlySaving;
            counted.UnionWith(insight.ContractIds);
        }

        var total = subs.Sum(Cost);
        return new SubscriptionAnalysis(
            subs.Count, total, Math.Round(total * 12, 2),
            subs.GroupBy(c => c.SubscriptionKind ?? (c.Category == ContractCategory.Tv ? SubscriptionKind.TvPackage : SubscriptionKind.Other))
                .Select(g => new SubscriptionKindTotal(g.Key, g.Count(), g.Sum(Cost)))
                .OrderByDescending(k => k.MonthlyCost).ToList(),
            ordered2, Math.Round(potential, 2), subs.Count(c => c.Usage == UsageFrequency.Unknown));
    }

    private static int UsageRank(UsageFrequency u) => u switch
    {
        UsageFrequency.Daily => 0,
        UsageFrequency.Weekly => 1,
        UsageFrequency.Unknown => 2,
        UsageFrequency.Monthly => 3,
        UsageFrequency.Rarely => 4,
        _ => 5,
    };

    private static string Name(Contract c) => c.PlanName is { Length: > 0 } p ? $"{c.ProviderName} {p}" : c.ProviderName;

    private static string ProviderKey(Contract c) => c.ProviderId?.ToString() ?? c.ProviderName.Trim().ToLowerInvariant();

    private static string ProviderKey(ServicePlan p) => p.ProviderId.ToString();

    private static bool SameProvider(Contract a, Contract b) => ProviderKey(a) == ProviderKey(b);

    /// <summary>Plano pavadinimas be atsiskaitymo periodo žodžių („Premium metinis“ → „premium“).</summary>
    private static string NameStem(string name) => string.Join(' ', name.ToLowerInvariant()
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Where(w => w is not ("metinis" or "metinė" or "mėnesinis" or "mėnesinė" or "(metinis)" or "(mėnesinis)" or "annual" or "monthly")));

    public static string KindName(SubscriptionKind kind) => kind switch
    {
        SubscriptionKind.VideoStreaming => "Filmai ir serialai",
        SubscriptionKind.Music => "Muzika",
        SubscriptionKind.TvPackage => "Televizija",
        SubscriptionKind.Sports => "Sportas",
        SubscriptionKind.Gaming => "Žaidimai",
        SubscriptionKind.Cloud => "Debesų saugykla",
        SubscriptionKind.News => "Naujienos ir knygos",
        SubscriptionKind.Software => "Programos",
        SubscriptionKind.Fitness => "Sportas ir sveikata",
        _ => "Kita",
    };
}
