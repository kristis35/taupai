using System.Text.Json.Nodes;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Atskiros JSON schemos kiekvienai paslaugai (elektra, mobilusis ryšys, internetas). Visos turi bendrą dalį
/// (tiekėjas, planas, kaina, sutarties datos) ir paslaugai būdingus <c>plan</c> bei <c>usage</c> blokus.
/// Visi laukai privalomi, bet gali būti <c>null</c> – AI grąžina null, jei reikšmės dokumente nėra.
/// Tai loginė schema (saugoma DB, naudoja frontendas). AI siunčiama jos versija be <c>null</c> – žr.
/// <see cref="ExtractionWireFormat"/>.
/// </summary>
public static class ExtractionSchemas
{
    public static readonly IReadOnlySet<ContractCategory> Supported =
        new HashSet<ContractCategory>
        {
            ContractCategory.Electricity, ContractCategory.Mobile, ContractCategory.Internet, ContractCategory.Tv, ContractCategory.Subscription,
        };

    public static bool IsSupported(ContractCategory category) => Supported.Contains(category);

    /// <summary>Kategorijos schema kaip JSON objektas.</summary>
    public static JsonObject For(ContractCategory category) => category switch
    {
        ContractCategory.Electricity => Build(ElectricityPlan(), ElectricityUsage()),
        ContractCategory.Mobile => Build(MobilePlan(), MobileUsage()),
        ContractCategory.Internet => Build(InternetPlan(), InternetUsage()),
        ContractCategory.Tv => Build(TvPlan(), TvUsage()),
        ContractCategory.Subscription => Build(SubscriptionPlan(), SubscriptionUsage()),
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Ištraukimo schema šiai paslaugai nesukurta."),
    };

    // ---------- Bendra dalis ----------

    /// <summary>
    /// Laukai, kuriuos vartotojas tikrina ir gali taisyti (visų reikšmių keliai, pvz. <c>pricing.monthlyCost</c>),
    /// be AI vertinimo laukų (<c>confidence</c>, <c>uncertainFields</c>).
    /// </summary>
    public static IReadOnlyList<string> FieldPaths(ContractCategory category) => LeafPaths(For(category))
        .Where(p => p is not ("confidence" or "uncertainFields"))
        .ToList();

    private static JsonObject Build(JsonObject plan, JsonObject usage)
    {
        var schema = BuildFields(plan, usage);
        var props = (JsonObject)schema["properties"]!;
        // Laukų patikimumas: AI pažymi abejotinas reikšmes – patikros ekrane jos paryškinamos.
        var paths = LeafPaths(schema).Where(p => p is not ("confidence" or "notes" or "matchesCategory")).ToList();
        props["uncertainFields"] = new JsonObject
        {
            ["type"] = "array",
            ["items"] = new JsonObject
            {
                ["type"] = "string",
                ["enum"] = new JsonArray(paths.Select(p => (JsonNode?)JsonValue.Create(p)).ToArray()),
            },
            ["description"] = "Paths of filled fields whose value you are not sure about (hard to read, ambiguous, "
                + "or derived rather than stated). Empty array if all filled values are clearly stated.",
        };
        ((JsonArray)schema["required"]!).Add("uncertainFields");
        return schema;
    }

    /// <summary>Visų lapų (ne objektų) keliai schemoje, pvz. <c>provider.name</c>.</summary>
    private static IEnumerable<string> LeafPaths(JsonObject schema, string prefix = "")
    {
        if (schema["properties"] is not JsonObject props) yield break;
        foreach (var (key, value) in props)
        {
            var path = prefix + key;
            if (value is JsonObject child && child["properties"] is not null)
            {
                foreach (var p in LeafPaths(child, path + ".")) yield return p;
            }
            else
            {
                yield return path;
            }
        }
    }

    private static JsonObject BuildFields(JsonObject plan, JsonObject usage) => Obj(new()
    {
        ["documentKind"] = Enum("Document kind: bill (sąskaita), contract (sutartis or its annex), offer (pasiūlymas/kainoraštis), other.",
            nullable: false, "bill", "contract", "offer", "other"),
        ["matchesCategory"] = Bool("Whether the document is actually about this service type. false if it is about a different service.", nullable: false),
        ["provider"] = Obj(new()
        {
            ["name"] = Str("Provider (tiekėjas / operatorius) brand or company name, e.g. 'Ignitis', 'Telia', 'Bitė'."),
            ["companyCode"] = Str("Provider company code (įmonės kodas) if printed."),
        }, "Service provider."),
        ["planName"] = Str("Plan / tariff / package name exactly as written (planas, planas, paslaugų planas, tarifas)."),
        ["contractNumber"] = Str("Contract number (sutarties numeris)."),
        ["customerNumber"] = Str("Customer / account / client number (kliento, abonento, mokėtojo kodas). Not a personal identity code."),
        ["documentDate"] = Date("Issue date of the document (išrašymo / sudarymo data)."),
        ["billingPeriod"] = Obj(new()
        {
            ["start"] = Date("First day of the billing period."),
            ["end"] = Date("Last day of the billing period."),
        }, "Billing / accounting period (atsiskaitymo laikotarpis). Nulls for contracts and offers."),
        ["pricing"] = Obj(new()
        {
            ["monthlyCost"] = Num("Regular monthly price for this service in EUR including VAT (mėnesio mokestis). For a bill covering one month, the amount charged for the service in that month. Null if it cannot be read directly."),
            ["amountDue"] = Num("Total amount to pay shown on a bill (mokėtina suma) in EUR. Null for contracts and offers."),
            ["currency"] = Str("ISO currency code, normally 'EUR'."),
            ["vatIncluded"] = Bool("Whether the prices above include VAT (PVM)."),
            ["discountEndDate"] = Date("Date the current promotional price / discount ends (nuolaida galioja iki)."),
            ["monthlyCostAfterDiscount"] = Num("Monthly price in EUR after the discount ends."),
        }, "Prices in EUR."),
        ["contractTerms"] = Obj(new()
        {
            ["startDate"] = Date("Contract start date (sutarties pradžia / įsigaliojimas)."),
            ["endDate"] = Date("Fixed-term contract end date (terminuotos sutarties pabaiga). Compute it only if the document states both start date and term."),
            ["termMonths"] = Int("Contract term in months (sutarties terminas, pvz. 24 mėn.)."),
            ["autoRenewal"] = Bool("Whether the contract renews automatically after the term."),
            ["noticePeriodDays"] = Int("Notice period in days required to terminate (įspėjimo terminas)."),
            ["terminationFee"] = Num("Early termination fee in EUR (netesybos, išankstinio nutraukimo mokestis), if a fixed amount is stated."),
            ["terminationTerms"] = Str("Short summary in Lithuanian of early termination conditions, e.g. 'grąžinama nuolaida už likusius mėnesius'."),
        }, "Contract dates and terms."),
        ["plan"] = plan,
        ["usage"] = usage,
        ["confidence"] = Enum("Overall confidence in the extracted values: high, medium, low (e.g. low for blurry scans).", nullable: false, "high", "medium", "low"),
        ["notes"] = Str("Short notes in Lithuanian about anything ambiguous or important for comparing offers. Null if nothing."),
    });

    // ---------- Elektra ----------

    private static JsonObject ElectricityPlan() => Obj(new()
    {
        ["pricingType"] = Enum("Electricity price type: fixed (fiksuota kaina), variable (kintama, perskaičiuojama periodiškai), exchange (biržos kaina, Nord Pool), mixed.",
            nullable: true, "fixed", "variable", "exchange", "mixed"),
        ["timeZones"] = Enum("Metering time zones (laiko zonos): one_zone (vienos laiko zonos), two_zones (dieninis / naktinis), four_zones.",
            nullable: true, "one_zone", "two_zones", "four_zones"),
        ["energyPricePerKwh"] = Num("Energy (electricity commodity) price in EUR per kWh including VAT. For two zones use the day price."),
        ["nightEnergyPricePerKwh"] = Num("Night / weekend energy price in EUR per kWh including VAT (two-zone plans)."),
        ["distributionPricePerKwh"] = Num("Distribution / transmission (persiuntimo, skirstymo, ESO) price in EUR per kWh including VAT, if shown separately."),
        ["totalPricePerKwh"] = Num("All-in price per kWh in EUR including VAT if stated as a single number."),
        ["fixedMonthlyFee"] = Num("Fixed monthly fee in EUR including VAT (abonentinis / pastovusis mokestis, galios mokestis)."),
        ["greenEnergy"] = Bool("Whether the plan is marked as green / renewable energy (žalioji energija)."),
    }, "Electricity plan / tariff.");

    private static JsonObject ElectricityUsage() => Obj(new()
    {
        ["consumptionKwh"] = Num("Electricity consumed in the billing period, kWh (suvartota)."),
        ["dayKwh"] = Num("Day-zone consumption in kWh, if split by zone."),
        ["nightKwh"] = Num("Night-zone consumption in kWh, if split by zone."),
        ["annualKwh"] = Num("Annual consumption in kWh if stated (e.g. on a contract or a yearly summary)."),
        ["energyCost"] = Num("Amount for energy in the period, EUR including VAT."),
        ["distributionCost"] = Num("Amount for distribution / transmission in the period, EUR including VAT."),
    }, "Electricity consumption for the billing period.");

    // ---------- Mobilusis ryšys ----------

    private static JsonObject MobilePlan() => Obj(new()
    {
        ["lineCount"] = Int("Number of mobile numbers / SIM cards on this document."),
        ["dataGb"] = Num("Included mobile data per month in GB. Null if unlimited or not stated."),
        ["unlimitedData"] = Bool("Whether mobile data is unlimited (neribotas internetas)."),
        ["minutes"] = Int("Included call minutes per month. Null if unlimited or not stated."),
        ["unlimitedMinutes"] = Bool("Whether calls are unlimited (neriboti pokalbiai)."),
        ["sms"] = Int("Included SMS per month. Null if unlimited or not stated."),
        ["unlimitedSms"] = Bool("Whether SMS are unlimited."),
        ["euRoamingDataGb"] = Num("Data allowance in EU roaming in GB (ES tarptinklinis ryšys)."),
        ["network5g"] = Bool("Whether 5G is included."),
    }, "Mobile plan allowances.");

    private static JsonObject MobileUsage() => Obj(new()
    {
        ["dataUsedGb"] = Num("Mobile data used in the billing period, GB (convert MB to GB)."),
        ["minutesUsed"] = Int("Call minutes used in the billing period."),
        ["smsUsed"] = Int("SMS sent in the billing period."),
        ["extraCharges"] = Num("Charges beyond the plan (viršijimai, papildomos paslaugos, tarptinklinis) in EUR including VAT."),
        ["deviceInstallmentMonthly"] = Num("Monthly device installment (įrenginio įmoka, išsimokėtinai) in EUR."),
        ["deviceInstallmentEndDate"] = Date("Date the device installments end."),
    }, "Mobile usage for the billing period.");

    // ---------- Internetas ----------

    private static JsonObject InternetPlan() => Obj(new()
    {
        ["technology"] = Enum("Connection technology: fiber (šviesolaidis, FTTH), vdsl (VDSL / DSL / varinis), cable (kabelinis, coax), mobile (4G/5G mobilusis namų internetas), fixed_wireless, satellite, other.",
            nullable: true, "fiber", "vdsl", "cable", "mobile", "fixed_wireless", "satellite", "other"),
        ["downloadMbps"] = Num("Download speed in Mbps (parsisiuntimo greitis). Convert Gbps to Mbps."),
        ["uploadMbps"] = Num("Upload speed in Mbps (išsiuntimo greitis)."),
        ["dataCapGb"] = Num("Monthly data cap in GB. Null if unlimited or not stated."),
        ["includesTv"] = Bool("Whether the package also includes TV (televizija)."),
        ["equipmentMonthlyFee"] = Num("Monthly router / equipment rent in EUR including VAT (įrangos nuoma)."),
    }, "Home internet plan.");

    private static JsonObject InternetUsage() => Obj(new()
    {
        ["dataUsedGb"] = Num("Data used in the billing period in GB, if shown (mobile home internet)."),
        ["extraCharges"] = Num("Charges beyond the plan in EUR including VAT."),
    }, "Home internet usage for the billing period.");

    // ---------- Televizija (NEXT-03) ----------

    private static JsonObject TvPlan() => Obj(new()
    {
        ["technology"] = Enum("TV delivery: iptv (interaktyvi TV per internetą), cable (kabelinė), satellite (palydovinė), terrestrial (antžeminė), streaming (tik internetu, programėlė), other.",
            nullable: true, "iptv", "cable", "satellite", "terrestrial", "streaming", "other"),
        ["channelCount"] = Int("Number of TV channels in the package (kanalų skaičius)."),
        ["includedServices"] = Str("Streaming services included in the package, comma-separated (e.g. 'Go3, Telia Play, HBO Max'). Null if none."),
        ["equipmentMonthlyFee"] = Num("Monthly TV box / equipment rent in EUR including VAT (priedėlio nuoma)."),
        ["bundledWithInternet"] = Bool("Whether the TV is sold together with internet in one package."),
    }, "TV package.");

    private static JsonObject TvUsage() => Obj(new()
    {
        ["extraCharges"] = Num("Extra charges in the period (filmų nuoma, papildomi paketai) in EUR including VAT."),
    }, "TV usage for the billing period.");

    // ---------- Prenumeratos (NEXT-03) ----------

    private static JsonObject SubscriptionPlan() => Obj(new()
    {
        ["serviceKind"] = Enum("Kind of subscription: video_streaming (filmai, serialai), music, tv_package, sports, gaming, cloud (debesų saugykla), news (naujienos, knygos, žurnalai), software, fitness, other.",
            nullable: true, "video_streaming", "music", "tv_package", "sports", "gaming", "cloud", "news", "software", "fitness", "other"),
        ["billingCycle"] = Enum("How often it is charged: monthly, quarterly, annual.", nullable: true, "monthly", "quarterly", "annual"),
        ["chargedAmount"] = Num("Amount charged per billing cycle in EUR including VAT (for annual plans – the yearly amount)."),
        ["userCount"] = Int("Number of users / profiles / accounts included (e.g. 6 for a family plan)."),
        ["nextRenewalDate"] = Date("Next renewal / charge date if stated."),
    }, "Subscription plan.");

    private static JsonObject SubscriptionUsage() => Obj(new()
    {
        ["trialEndDate"] = Date("Date a free trial or promotional period ends, if stated."),
    }, "Subscription details for the period.");

    // ---------- Pagalbinės ----------

    private static JsonObject Obj(Dictionary<string, JsonNode> properties, string? description = null)
    {
        var props = new JsonObject();
        foreach (var (key, value) in properties) props[key] = value;
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = props,
            ["required"] = new JsonArray(properties.Keys.Select(k => (JsonNode)JsonValue.Create(k)).ToArray()),
            ["additionalProperties"] = false,
        };
        if (description is not null) schema["description"] = description;
        return schema;
    }

    private static JsonObject Nullable(string type, string description) =>
        new() { ["type"] = new JsonArray(type, "null"), ["description"] = description };

    private static JsonObject Str(string description) => Nullable("string", description);
    private static JsonObject Num(string description) => Nullable("number", description);
    private static JsonObject Int(string description) => Nullable("integer", description);

    private static JsonObject Bool(string description, bool nullable = true) => nullable
        ? Nullable("boolean", description)
        : new JsonObject { ["type"] = "boolean", ["description"] = description };

    private static JsonObject Date(string description) => Str(description + " Format YYYY-MM-DD.");

    private static JsonObject Enum(string description, bool nullable, params string[] values)
    {
        var options = new JsonArray(values.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());
        if (nullable) options.Add(null);
        return new JsonObject
        {
            ["type"] = nullable ? new JsonArray("string", "null") : "string",
            ["enum"] = options,
            ["description"] = description,
        };
    }
}
