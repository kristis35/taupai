using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// AI rezultato patikra prieš išsaugant: datos turi būti tikros <c>YYYY-MM-DD</c>, sumos ir kiekiai –
/// neneigiami ir baigtiniai. Netinkamos reikšmės pakeičiamos <c>null</c> (geriau nežinoti nei klaidinti).
/// </summary>
public static class ExtractionResultSanitizer
{
    private static readonly string[] DateKeys = ["Date", "start", "end"];

    public static string Sanitize(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Rezultatas nėra JSON objektas.");
        Walk(root);
        return root.ToJsonString();
    }

    private static void Walk(JsonObject obj)
    {
        foreach (var key in obj.Select(p => p.Key).ToList())
        {
            var node = obj[key];
            switch (node)
            {
                case JsonObject child:
                    Walk(child);
                    break;
                case JsonValue value when value.GetValueKind() == JsonValueKind.String && IsDateKey(key):
                    obj[key] = DateOnly.TryParseExact(value.GetValue<string>().Trim(), "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                        ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : null;
                    break;
                case JsonValue value when value.GetValueKind() == JsonValueKind.Number:
                    var number = value.GetValue<double>();
                    if (!double.IsFinite(number) || number < 0) obj[key] = null;
                    break;
                case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                    var text = value.GetValue<string>().Trim();
                    obj[key] = text.Length == 0 ? null : text;
                    break;
            }
        }
    }

    private static bool IsDateKey(string key) => DateKeys.Any(k => key.EndsWith(k, StringComparison.Ordinal));
}
