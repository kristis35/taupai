using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Data.Configurations;

/// <summary>
/// Pradinis pasiūlymų katalogas – vieši Lietuvos teikėjų pasiūlymai, patikrinti jų svetainėse 2026-12-10
/// (šaltinis – <see cref="ServicePlan.SourceUrl"/> / <see cref="PlanPriceVersion.SourceUrl"/>). Kainos su PVM.
/// Ko šaltinyje nebuvo (pvz. išankstinio nutraukimo mokestis), paliekama null – nespėliojama.
/// Id fiksuoti, kad migracijos būtų deterministinės. Toliau katalogas prižiūrimas per administravimo API.
/// </summary>
internal static class OfferSeed
{
    private static readonly DateTimeOffset Seeded = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Checked = new(2026, 12, 10);

    private static readonly Guid Ignitis = Guid.Parse("0193a000-0000-7000-8000-000000000001");
    private static readonly Guid Telia = Guid.Parse("0193a000-0000-7000-8000-000000000005");
    private static readonly Guid Tele2 = Guid.Parse("0193a000-0000-7000-8000-000000000007");
    private static readonly Guid Cgates = Guid.Parse("0193a000-0000-7000-8000-000000000009");
    private static readonly Guid Netflix = Guid.Parse("0193a000-0000-7000-8000-00000000000c");
    private static readonly Guid Spotify = Guid.Parse("0193a000-0000-7000-8000-00000000000d");
    private static readonly DateOnly CheckedSubscriptions = new(2026, 12, 14);

    private const string IgnitisPublic = "https://ignitis.lt/elektra-namams";
    private const string IgnitisPublicPrevious = "https://ignitis.lt/ankstesnes-elektros-kainos";
    private const string IgnitisSpecial = "https://ignitis.lt/speciali-elektros-kaina-naujiems-klientams";
    private const string TeliaMobile = "https://www.telia.lt/privatiems/mobilusis-rysys/planai";
    private const string Tele2Mobile = "https://tele2.lt/privatiems/planai";
    private const string TeliaInternet = "https://www.telia.lt/privatiems/internetas/namams";
    private const string CgatesInternet = "https://www.cgates.lt/internetas/sviesolaidinis-internetas/";
    private const string NetflixPrices = "https://help.netflix.com/en/node/24926/lt";
    private const string SpotifyPremium = "https://www.spotify.com/lt-en/premium/";

    private static Guid PlanId(int n) => Guid.Parse($"0193b000-0000-7000-8000-{n:D12}");
    private static Guid PriceId(int n) => Guid.Parse($"0193b100-0000-7000-8000-{n:D12}");

    private static ServicePlan Plan(int n, Guid provider, ContractCategory category, string name, string source,
        Action<ServicePlan> configure)
    {
        var plan = new ServicePlan
        {
            Id = PlanId(n),
            ProviderId = provider,
            Category = category,
            Name = name,
            SourceUrl = source,
            CreatedAt = Seeded,
            UpdatedAt = Seeded,
        };
        configure(plan);
        return plan;
    }

    private static PlanPriceVersion Price(int n, int plan, DateOnly from, DateOnly? to, decimal monthlyFee, string source,
        decimal? kwh = null, decimal? oneTimeFee = null, string? notes = null, DateOnly? checkedOn = null) => new()
    {
        Id = PriceId(n),
        ServicePlanId = PlanId(plan),
        ValidFrom = from,
        ValidTo = to,
        MonthlyFee = monthlyFee,
        EnergyPricePerKwh = kwh,
        OneTimeFee = oneTimeFee,
        SourceUrl = source,
        CheckedAt = checkedOn ?? Checked,
        Notes = notes,
        CreatedAt = Seeded,
        UpdatedAt = Seeded,
    };

    private const string PublicSupplyNote =
        "Visuomeninis tiekimas: buitiniai vartotojai, praėjusiais metais suvartoję mažiau nei 1000 kWh, " +
        "taip pat turėję VT sutartį iki 2025-04-30, kai objektas prijungtas iki 2022-07-01. Kainą tvirtina VERT kas pusmetį.";

    private static void PublicSupply(ServicePlan p)
    {
        p.ElectricityPricing = ElectricityPricing.Regulated;
        p.MaxAnnualConsumptionKwh = 1000;
        p.ContractTermMonths = 0;
        p.Notes = PublicSupplyNote;
    }

    private static void TeliaMobilePlan(ServicePlan p, decimal? gb, decimal standardPrice)
    {
        p.ContractTermMonths = 24;
        p.DataGb = gb;
        p.DataUnlimited = gb is null;
        p.MinutesUnlimited = true;
        p.Notes = $"Kaina su 24 mėn. sutartimi. Kaina be įsipareigojimo – {standardPrice:0.00} €/mėn. Neribotos MIN ir SMS Lietuvoje.";
    }

    private static void Tele2MobilePlan(ServicePlan p, decimal? gb, decimal comparablePrice)
    {
        p.ContractTermMonths = 24;
        p.DataGb = gb;
        p.DataUnlimited = gb is null;
        p.MinutesUnlimited = true;
        p.Notes = $"Kaina galioja sudarius 24 mėn. sutartį; praėjus 24 mėn. nuolaida nebetaikoma. " +
                  $"Palyginamoji (neterminuotos sutarties) kaina – {comparablePrice:0.00} €/mėn.";
    }

    private static void Fiber(ServicePlan p, int mbps, int termMonths)
    {
        p.InternetTechnology = InternetTechnology.Fiber;
        p.DownloadMbps = mbps;
        p.ContractTermMonths = termMonths;
        p.RequiresAvailabilityCheck = true;
    }

    private static void CgatesPlan(ServicePlan p, int mbps, decimal standardPrice)
    {
        Fiber(p, mbps, 24);
        p.NewCustomersOnly = true;
        p.Notes = $"Riboto laiko pasiūlymas naujiems privatiems klientams su 24 mėn. sutartimi (įprasta kaina {standardPrice:0.00} €/mėn.). " +
                  "Wi-Fi įranga – papildomai nuo 5 €/mėn.";
    }

    public static readonly ServicePlan[] Plans =
    [
        // --- Elektra (Ignitis) ---
        Plan(1, Ignitis, ContractCategory.Electricity, "Visuomeninis tiekimas – Standartinis (viena laiko zona)", IgnitisPublic,
            p => { PublicSupply(p); p.Description = "Be mėnesio mokesčio."; }),
        Plan(2, Ignitis, ContractCategory.Electricity, "Visuomeninis tiekimas – Namai (viena laiko zona)", IgnitisPublic,
            p => { PublicSupply(p); p.Description = "3,00 €/mėn. mokestis, mažesnė kWh kaina."; }),
        Plan(3, Ignitis, ContractCategory.Electricity, "Optimalus – speciali kaina naujiems klientams (viena laiko zona)", IgnitisSpecial,
            p =>
            {
                p.Description = "Nepriklausomas tiekimas, „Ignitis“ tiekimo kaina fiksuota 18 mėn.";
                p.ElectricityPricing = ElectricityPricing.Fixed;
                p.PriceFixedMonths = 18;
                p.NewCustomersOnly = true;
                p.AvailableUntil = new DateOnly(2026, 12, 14);
                p.Notes = "Pasiūlymas galioja iki 2026-12-14 (imtinai), kaina taikoma nuo 2027-01-01. Fiksuota tik „Ignitis“ dalis " +
                          "(0,1649 €/kWh); persiuntimo ir kitos reguliuojamos dedamosios keičiasi sausio 1 d. ir liepos 1 d. " +
                          "Įsipareigojimo terminas ir nutraukimo mokestis šaltinyje nenurodyti.";
            }),

        // --- Mobilusis ryšys (Telia) ---
        Plan(10, Telia, ContractCategory.Mobile, "4G Mobilus S", TeliaMobile, p => TeliaMobilePlan(p, 5, 18.90m)),
        Plan(11, Telia, ContractCategory.Mobile, "5G Mobilus M", TeliaMobile, p => TeliaMobilePlan(p, 10, 23.90m)),
        Plan(12, Telia, ContractCategory.Mobile, "5G Mobilus L", TeliaMobile, p => TeliaMobilePlan(p, 25, 26.90m)),
        Plan(13, Telia, ContractCategory.Mobile, "5G Mobilus XXL", TeliaMobile, p => TeliaMobilePlan(p, null, 38.90m)),

        // --- Mobilusis ryšys (Tele2) ---
        Plan(20, Tele2, ContractCategory.Mobile, "6 GB, neriboti pokalbiai ir SMS", Tele2Mobile, p => Tele2MobilePlan(p, 6, 16.10m)),
        Plan(21, Tele2, ContractCategory.Mobile, "20 GB, neriboti pokalbiai ir SMS", Tele2Mobile, p => Tele2MobilePlan(p, 20, 23.70m)),
        Plan(22, Tele2, ContractCategory.Mobile, "50 GB, neriboti pokalbiai ir SMS", Tele2Mobile, p => Tele2MobilePlan(p, 50, 27.50m)),
        Plan(23, Tele2, ContractCategory.Mobile, "Neriboti GB, neriboti pokalbiai ir SMS", Tele2Mobile, p => Tele2MobilePlan(p, null, 35.70m)),

        // --- Internetas (Telia šviesolaidis) ---
        Plan(30, Telia, ContractCategory.Internet, "Šviesolaidis 250 Mbps (24 mėn.)", TeliaInternet, p => Fiber(p, 250, 24)),
        Plan(31, Telia, ContractCategory.Internet, "Šviesolaidis 500 Mbps (24 mėn.)", TeliaInternet, p => Fiber(p, 500, 24)),
        Plan(32, Telia, ContractCategory.Internet, "Šviesolaidis 1 Gbps (24 mėn.)", TeliaInternet, p => Fiber(p, 1000, 24)),
        Plan(33, Telia, ContractCategory.Internet, "Šviesolaidis 2 Gbps (24 mėn.)", TeliaInternet, p => Fiber(p, 2000, 24)),
        Plan(34, Telia, ContractCategory.Internet, "Šviesolaidis 250 Mbps (be įsipareigojimo)", TeliaInternet, p => Fiber(p, 250, 0)),
        Plan(35, Telia, ContractCategory.Internet, "Šviesolaidis 500 Mbps (be įsipareigojimo)", TeliaInternet, p => Fiber(p, 500, 0)),
        Plan(36, Telia, ContractCategory.Internet, "Šviesolaidis 1 Gbps (be įsipareigojimo)", TeliaInternet, p => Fiber(p, 1000, 0)),
        Plan(37, Telia, ContractCategory.Internet, "Šviesolaidis 2 Gbps (be įsipareigojimo)", TeliaInternet, p => Fiber(p, 2000, 0)),

        // --- Internetas (Cgates šviesolaidis) ---
        Plan(40, Cgates, ContractCategory.Internet, "INTERNETAS 300", CgatesInternet, p => CgatesPlan(p, 300, 16.90m)),
        Plan(41, Cgates, ContractCategory.Internet, "INTERNETAS 500", CgatesInternet, p => CgatesPlan(p, 500, 18.90m)),
        Plan(42, Cgates, ContractCategory.Internet, "INTERNETAS 1000", CgatesInternet, p => CgatesPlan(p, 1000, 23.90m)),
        Plan(43, Cgates, ContractCategory.Internet, "INTERNETAS 2500", CgatesInternet, p => CgatesPlan(p, 2500, 31.90m)),

        // --- Prenumeratos (NEXT-03), patikrinta 2026-12-14 ---
        Plan(50, Netflix, ContractCategory.Subscription, "Basic", NetflixPrices, p => Streaming(p, SubscriptionKind.VideoStreaming, 1, "HD, 1 įrenginys vienu metu")),
        Plan(51, Netflix, ContractCategory.Subscription, "Standard", NetflixPrices, p => Streaming(p, SubscriptionKind.VideoStreaming, 1, "Full HD, 2 įrenginiai vienu metu")),
        Plan(52, Netflix, ContractCategory.Subscription, "Premium", NetflixPrices, p => Streaming(p, SubscriptionKind.VideoStreaming, 1, "4K, 4 įrenginiai vienu metu")),
        Plan(53, Spotify, ContractCategory.Subscription, "Premium Individual", SpotifyPremium, p => Streaming(p, SubscriptionKind.Music, 1, "1 paskyra")),
        Plan(54, Spotify, ContractCategory.Subscription, "Premium Student", SpotifyPremium, p => Streaming(p, SubscriptionKind.Music, 1, "Tik studentams")),
        Plan(55, Spotify, ContractCategory.Subscription, "Premium Duo", SpotifyPremium, p => Streaming(p, SubscriptionKind.Music, 2, "2 paskyros, tas pats adresas")),
        Plan(56, Spotify, ContractCategory.Subscription, "Premium Family", SpotifyPremium, p => Streaming(p, SubscriptionKind.Music, 6, "Iki 6 paskyrų, tas pats adresas")),
    ];

    private static void Streaming(ServicePlan p, SubscriptionKind kind, int users, string description)
    {
        p.SubscriptionKind = kind;
        p.MaxUsers = users > 1 ? users : null;
        p.Description = description;
        p.ContractTermMonths = 0;
        p.EarlyTerminationFee = 0;
    }

    private static readonly DateOnly H2026 = new(2026, 7, 1);
    private static readonly DateOnly EndOf2026 = new(2026, 12, 31);
    private static readonly DateOnly Jan2027 = new(2027, 1, 1);
    private static readonly DateOnly H1End2027 = new(2027, 6, 30);

    public static readonly PlanPriceVersion[] Prices =
    [
        // Visuomeninis tiekimas: 2026 II pusm. ir 2027 I pusm. kainos
        Price(1, 1, H2026, EndOf2026, 0m, IgnitisPublicPrevious, kwh: 0.240m),
        Price(2, 1, Jan2027, H1End2027, 0m, IgnitisPublic, kwh: 0.295m),
        Price(3, 2, H2026, EndOf2026, 3.00m, IgnitisPublicPrevious, kwh: 0.224m),
        Price(4, 2, Jan2027, H1End2027, 3.00m, IgnitisPublic, kwh: 0.280m),
        Price(5, 3, Jan2027, null, 5.00m, IgnitisSpecial, kwh: 0.266m,
            notes: "Mėnesio mokestis: „Ignitis“ 2,00 € + ESO plano „Namai“ 3,00 €. kWh kaina – galutinė su persiuntimu ir PVM (nuo 2027-01-01)."),

        Price(10, 10, Checked, null, 14.90m, TeliaMobile),
        Price(11, 11, Checked, null, 19.89m, TeliaMobile),
        Price(12, 12, Checked, null, 23.90m, TeliaMobile),
        Price(13, 13, Checked, null, 30.90m, TeliaMobile),

        Price(20, 20, Checked, null, 13.50m, Tele2Mobile),
        Price(21, 21, Checked, null, 19.90m, Tele2Mobile),
        Price(22, 22, Checked, null, 24.90m, Tele2Mobile),
        Price(23, 23, Checked, null, 27.90m, Tele2Mobile),

        Price(30, 30, Checked, null, 14.95m, TeliaInternet),
        Price(31, 31, Checked, null, 18.95m, TeliaInternet),
        Price(32, 32, Checked, null, 23.95m, TeliaInternet),
        Price(33, 33, Checked, null, 24.95m, TeliaInternet),
        Price(34, 34, Checked, null, 17.95m, TeliaInternet),
        Price(35, 35, Checked, null, 21.95m, TeliaInternet),
        Price(36, 36, Checked, null, 26.95m, TeliaInternet),
        Price(37, 37, Checked, null, 32.95m, TeliaInternet),

        Price(40, 40, Checked, null, 9.99m, CgatesInternet, oneTimeFee: 19.95m, notes: "Aktyvacijos mokestis 19,95 €."),
        Price(41, 41, Checked, null, 16.90m, CgatesInternet, oneTimeFee: 19.95m, notes: "Aktyvacijos mokestis 19,95 €."),
        Price(42, 42, Checked, null, 18.90m, CgatesInternet, oneTimeFee: 19.95m, notes: "Aktyvacijos mokestis 19,95 €."),
        Price(43, 43, Checked, null, 29.90m, CgatesInternet, oneTimeFee: 19.95m, notes: "Aktyvacijos mokestis 19,95 €."),

        Price(50, 50, CheckedSubscriptions, null, 8.99m, NetflixPrices, checkedOn: CheckedSubscriptions),
        Price(51, 51, CheckedSubscriptions, null, 10.99m, NetflixPrices, notes: "Papildomas narys – 3,99 € per mėn.", checkedOn: CheckedSubscriptions),
        Price(52, 52, CheckedSubscriptions, null, 13.99m, NetflixPrices, notes: "Iki 2 papildomų narių po 3,99 € per mėn.", checkedOn: CheckedSubscriptions),
        Price(53, 53, CheckedSubscriptions, null, 8.99m, SpotifyPremium, checkedOn: CheckedSubscriptions),
        Price(54, 54, CheckedSubscriptions, null, 4.99m, SpotifyPremium, checkedOn: CheckedSubscriptions),
        Price(55, 55, CheckedSubscriptions, null, 11.99m, SpotifyPremium, checkedOn: CheckedSubscriptions),
        Price(56, 56, CheckedSubscriptions, null, 14.99m, SpotifyPremium, checkedOn: CheckedSubscriptions),
    ];
}
