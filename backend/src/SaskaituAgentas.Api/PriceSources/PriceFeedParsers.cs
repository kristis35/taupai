using System.Globalization;
using System.Text.Json;
using System.Xml.Linq;

namespace SaskaituAgentas.Api.PriceSources;

/// <summary>Viena plano kaina iš tiekėjo srauto.</summary>
public record FeedPrice(
    string? ExternalId,
    string? Name,
    DateOnly? ValidFrom,
    DateOnly? ValidTo,
    decimal MonthlyFee,
    decimal? EnergyPricePerKwh,
    decimal? DiscountedMonthlyFee,
    int? DiscountMonths,
    decimal? OneTimeFee,
    string? Url);

public record FeedParseResult(IReadOnlyList<FeedPrice> Items, IReadOnlyList<string> Warnings);

/// <summary>Biržos kainos taškas: intervalo pradžia (UTC) ir kaina €/MWh.</summary>
public record MarketPricePoint(DateTimeOffset Start, TimeSpan Resolution, decimal PriceEurMwh);

/// <summary>
/// Kainoraščių srautų formatai (aprašyti <c>docs/kainorasciu-saltiniai.md</c>):
/// JSON <c>{"plans":[{"id","name","validFrom","validTo","monthlyFee","energyPricePerKwh","discountedMonthlyFee","discountMonths","oneTimeFee","url"}]}</c>
/// ir CSV su tais pačiais stulpeliais (antraštės eilutė privaloma, skirtukas „,“ arba „;“, dešimtainis taškas).
/// </summary>
public static class PriceFeedParsers
{
    public const int MaxItems = 2000;

    public static FeedParseResult ParseJson(string content)
    {
        var warnings = new List<string>();
        var items = new List<FeedPrice>();
        using var doc = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 16 });
        var plans = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement
            : doc.RootElement.TryGetProperty("plans", out var p) ? p : throw new FormatException("Sraute nėra „plans“ masyvo.");
        var index = 0;
        foreach (var plan in plans.EnumerateArray())
        {
            index++;
            if (items.Count >= MaxItems) { warnings.Add($"Sraute daugiau nei {MaxItems} planų – likę praleisti."); break; }
            try
            {
                items.Add(new FeedPrice(
                    Str(plan, "id"), Str(plan, "name"), Date(Str(plan, "validFrom")), Date(Str(plan, "validTo")),
                    Num(plan, "monthlyFee") ?? throw new FormatException("nėra monthlyFee"),
                    Num(plan, "energyPricePerKwh"), Num(plan, "discountedMonthlyFee"), (int?)Num(plan, "discountMonths"),
                    Num(plan, "oneTimeFee"), Str(plan, "url")));
            }
            catch (Exception e) when (e is FormatException or InvalidOperationException)
            {
                warnings.Add($"Planas #{index} praleistas: {e.Message}");
            }
        }
        return new FeedParseResult(items, warnings);
    }

    public static FeedParseResult ParseCsv(string content)
    {
        var warnings = new List<string>();
        var items = new List<FeedPrice>();
        var lines = content.Replace("\r\n", "\n").Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
        if (lines.Count == 0) return new FeedParseResult(items, ["Tuščias failas."]);
        var separator = lines[0].Count(c => c == ';') > lines[0].Count(c => c == ',') ? ';' : ',';
        var header = SplitCsv(lines[0], separator).Select(h => h.Trim().ToLowerInvariant()).ToList();
        if (!header.Contains("monthlyfee")) throw new FormatException("CSV antraštėje nėra stulpelio monthlyFee.");

        for (var i = 1; i < lines.Count; i++)
        {
            if (items.Count >= MaxItems) { warnings.Add($"Sraute daugiau nei {MaxItems} eilučių – likusios praleistos."); break; }
            var cells = SplitCsv(lines[i], separator);
            string? Cell(string name)
            {
                var idx = header.IndexOf(name.ToLowerInvariant());
                return idx >= 0 && idx < cells.Count && !string.IsNullOrWhiteSpace(cells[idx]) ? cells[idx].Trim() : null;
            }
            try
            {
                items.Add(new FeedPrice(
                    Cell("id"), Cell("name"), Date(Cell("validFrom")), Date(Cell("validTo")),
                    Dec(Cell("monthlyFee")) ?? throw new FormatException("nėra monthlyFee"),
                    Dec(Cell("energyPricePerKwh")), Dec(Cell("discountedMonthlyFee")), (int?)Dec(Cell("discountMonths")),
                    Dec(Cell("oneTimeFee")), Cell("url")));
            }
            catch (FormatException e)
            {
                warnings.Add($"Eilutė {i + 1} praleista: {e.Message}");
            }
        }
        return new FeedParseResult(items, warnings);
    }

    /// <summary>
    /// ENTSO-E A44 (Publication_MarketDocument): TimeSeries → Period (timeInterval, resolution) → Point (position, price.amount).
    /// Vardų erdvės versijos skiriasi, todėl elementai ieškomi pagal vietinį vardą.
    /// </summary>
    public static IReadOnlyList<MarketPricePoint> ParseEntsoe(string xml)
    {
        var doc = XDocument.Parse(xml);
        var root = doc.Root ?? throw new FormatException("Tuščias XML.");
        if (root.Name.LocalName == "Acknowledgement_MarketDocument")
        {
            var reason = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "text")?.Value;
            // „No matching data found“ – duomenų dar nėra; ne klaida.
            if (reason?.Contains("No matching data", StringComparison.OrdinalIgnoreCase) == true) return [];
            throw new FormatException($"ENTSO-E atsakė klaida: {reason}");
        }

        var points = new Dictionary<DateTimeOffset, MarketPricePoint>();
        foreach (var period in root.Descendants().Where(e => e.Name.LocalName == "Period"))
        {
            var start = DateTimeOffset.Parse(Child(period, "timeInterval")?.Elements().First(e => e.Name.LocalName == "start").Value
                ?? throw new FormatException("Nėra timeInterval.start"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
            var resolution = System.Xml.XmlConvert.ToTimeSpan(Child(period, "resolution")?.Value ?? "PT60M");
            var ordered = period.Elements().Where(e => e.Name.LocalName == "Point")
                .Select(p => (Position: int.Parse(Child(p, "position")!.Value, CultureInfo.InvariantCulture),
                              Price: decimal.Parse(Child(p, "price.amount")!.Value, CultureInfo.InvariantCulture)))
                .OrderBy(p => p.Position).ToList();
            if (ordered.Count == 0) continue;

            // A03 kreivė: praleistos pozicijos reiškia tą pačią kainą kaip ankstesnė.
            var slots = ordered[^1].Position;
            var endInterval = Child(period, "timeInterval")?.Elements().FirstOrDefault(e => e.Name.LocalName == "end")?.Value;
            if (endInterval is not null)
            {
                var end = DateTimeOffset.Parse(endInterval, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
                slots = (int)Math.Round((end - start) / resolution);
            }
            var j = 0;
            decimal current = ordered[0].Price;
            for (var pos = 1; pos <= slots; pos++)
            {
                if (j < ordered.Count && ordered[j].Position == pos) current = ordered[j++].Price;
                var at = start + resolution * (pos - 1);
                points[at] = new MarketPricePoint(at, resolution, current);
            }
        }
        return points.Values.OrderBy(p => p.Start).ToList();
    }

    private static XElement? Child(XElement e, string localName) => e.Elements().FirstOrDefault(c => c.Name.LocalName == localName);

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.String ? v.GetString() : v.GetRawText()
            : null;

    private static decimal? Num(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null
            ? v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : Dec(v.GetString())
            : null;

    private static decimal? Dec(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        if (!decimal.TryParse(s.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            throw new FormatException($"neteisingas skaičius „{s}“");
        if (value < 0 || value > 100_000) throw new FormatException($"neleistina reikšmė {value}");
        return value;
    }

    private static DateOnly? Date(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null
        : DateOnly.TryParseExact(s.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
        : throw new FormatException($"neteisinga data „{s}“ (reikia YYYY-MM-DD)");

    private static List<string> SplitCsv(string line, char separator)
    {
        var cells = new List<string>();
        var current = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else current.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == separator) { cells.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        cells.Add(current.ToString());
        return cells;
    }
}
