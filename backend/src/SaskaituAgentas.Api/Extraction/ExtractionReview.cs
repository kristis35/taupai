using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// AI rezultato patikimumas ir vartotojo patikra: patikimumo nuskaitymas iš rezultato, vartotojo pateiktų
/// (patvirtintų / pataisytų) duomenų patikra pagal loginę schemą ir pakeistų laukų nustatymas.
/// </summary>
public static class ExtractionReview
{
    private const int MaxTextLength = 500;
    private const int MaxNotesLength = 2000;
    private static readonly string[] DateKeys = ["Date", "start", "end"];

    /// <summary>Bendras patikimumas ir abejotini laukai iš AI rezultato (tik žinomi laukų keliai).</summary>
    public static (ExtractionConfidence? Confidence, List<string> UncertainFields) ReadConfidence(
        ContractCategory category, string resultJson)
    {
        var root = JsonNode.Parse(resultJson) as JsonObject;
        ExtractionConfidence? confidence = root?["confidence"] is JsonValue c && c.GetValueKind() == JsonValueKind.String
            && Enum.TryParse<ExtractionConfidence>(c.GetValue<string>(), ignoreCase: true, out var parsed) ? parsed : null;

        var known = ExtractionSchemas.FieldPaths(category).ToHashSet();
        var uncertain = (root?["uncertainFields"] as JsonArray ?? [])
            .Select(n => n is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null)
            .Where(p => p is not null && known.Contains(p))
            .Select(p => p!)
            .Distinct()
            .ToList();
        return (confidence, uncertain);
    }

    /// <summary>
    /// Patikrina vartotojo pateiktus duomenis pagal kategorijos schemą ir grąžina normalizuotą JSON (tušti tekstai →
    /// null, AI vertinimo laukai – iš AI rezultato). Klaida – pranešimas vartotojui.
    /// </summary>
    public static (string? Json, string? Error) Normalize(ContractCategory category, JsonElement submitted, string aiResultJson)
    {
        if (submitted.ValueKind != JsonValueKind.Object)
            return (null, "Duomenys turi būti JSON objektas.");

        var schema = ExtractionSchemas.For(category);
        var input = JsonNode.Parse(submitted.GetRawText()) as JsonObject ?? [];
        var result = new JsonObject();
        if (NormalizeObject(schema, input, result, "") is { } error)
            return (null, error);

        // AI vertinimas lieka toks, kokį pateikė AI – vartotojas jo nekeičia.
        var ai = JsonNode.Parse(aiResultJson) as JsonObject;
        result["confidence"] = ai?["confidence"]?.DeepClone();
        result["uncertainFields"] = ai?["uncertainFields"]?.DeepClone() ?? new JsonArray();
        return (result.ToJsonString(), null);
    }

    /// <summary>Laukai, kurių reikšmės skiriasi (pvz. vartotojas pataisė AI rezultatą).</summary>
    public static List<string> ChangedFields(ContractCategory category, string originalJson, string verifiedJson)
    {
        var original = JsonNode.Parse(originalJson);
        var verified = JsonNode.Parse(verifiedJson);
        return ExtractionSchemas.FieldPaths(category)
            .Where(path => !SameValue(Get(original, path), Get(verified, path)))
            .ToList();
    }

    /// <summary>Reikšmė pagal kelią (pvz. <c>pricing.monthlyCost</c>).</summary>
    public static JsonNode? Get(JsonNode? root, string path)
    {
        foreach (var part in path.Split('.'))
            root = root is JsonObject o ? o[part] : null;
        return root;
    }

    private static string? NormalizeObject(JsonObject schema, JsonObject input, JsonObject output, string prefix)
    {
        var props = (JsonObject)schema["properties"]!;
        if (input.Select(p => p.Key).FirstOrDefault(k => !props.ContainsKey(k)) is { } unknown)
            return $"Nežinomas laukas: {prefix}{unknown}.";

        foreach (var (key, propNode) in props)
        {
            if (key is "confidence" or "uncertainFields") continue;
            var prop = (JsonObject)propNode!;
            var path = prefix + key;
            var value = input[key];

            if (prop["properties"] is not null)
            {
                if (value is not (JsonObject or null)) return $"Laukas {path} turi būti objektas.";
                var child = new JsonObject();
                if (NormalizeObject(prop, value as JsonObject ?? [], child, path + ".") is { } error) return error;
                output[key] = child;
                continue;
            }

            if (NormalizeLeaf(prop, key, path, value, out var normalized) is { } leafError) return leafError;
            output[key] = normalized;
        }
        return null;
    }

    private static string? NormalizeLeaf(JsonObject prop, string key, string path, JsonNode? value, out JsonNode? normalized)
    {
        normalized = null;
        var types = prop["type"] is JsonArray arr
            ? arr.Select(t => t!.GetValue<string>()).ToList()
            : [prop["type"]!.GetValue<string>()];
        var nullable = types.Remove("null");
        var type = types[0];

        if (value is JsonValue s && s.GetValueKind() == JsonValueKind.String && string.IsNullOrWhiteSpace(s.GetValue<string>())
            && type == "string")
            value = null;

        if (value is null)
            return nullable ? null : $"Laukas {path} privalomas.";
        if (value is not JsonValue v) return $"Netinkama lauko {path} reikšmė.";

        switch (type)
        {
            case "boolean" when v.GetValueKind() is JsonValueKind.True or JsonValueKind.False:
                normalized = JsonValue.Create(v.GetValue<bool>());
                return null;
            case "number" or "integer" when v.GetValueKind() == JsonValueKind.Number:
                var number = v.GetValue<decimal>();
                if (number < 0) return $"Lauko {path} reikšmė negali būti neigiama.";
                if (number > 10_000_000) return $"Lauko {path} reikšmė per didelė.";
                if (type == "integer")
                {
                    if (number != decimal.Truncate(number)) return $"Lauko {path} reikšmė turi būti sveikasis skaičius.";
                    normalized = JsonValue.Create((long)number);
                }
                else
                {
                    normalized = JsonValue.Create(number);
                }
                return null;
            case "string" when v.GetValueKind() == JsonValueKind.String:
                var text = v.GetValue<string>().Trim();
                if (prop["enum"] is JsonArray options && !options.Any(o => o?.GetValue<string>() == text))
                    return $"Netinkama lauko {path} reikšmė.";
                if (DateKeys.Any(k => key.EndsWith(k, StringComparison.Ordinal))
                    && !DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    return $"Lauko {path} data turi būti formatu MMMM-MM-DD.";
                if (text.Length > (key == "notes" ? MaxNotesLength : MaxTextLength))
                    return $"Lauko {path} tekstas per ilgas.";
                normalized = JsonValue.Create(text);
                return null;
            default:
                return $"Netinkamas lauko {path} reikšmės tipas.";
        }
    }

    private static bool SameValue(JsonNode? a, JsonNode? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a is JsonValue va && b is JsonValue vb
            && va.GetValueKind() == JsonValueKind.Number && vb.GetValueKind() == JsonValueKind.Number)
            return va.GetValue<decimal>() == vb.GetValue<decimal>();
        return JsonNode.DeepEquals(a, b);
    }
}
