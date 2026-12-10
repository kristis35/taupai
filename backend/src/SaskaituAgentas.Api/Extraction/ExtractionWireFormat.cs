using System.Text.Json;
using System.Text.Json.Nodes;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Extraction;

/// <summary>
/// Claude API structured outputs leidžia ne daugiau kaip 16 laukų su jungtiniu tipu (<c>"type": ["string", "null"]</c>,
/// <c>anyOf</c>) vienoje užklausoje, o mūsų schemose tokių laukų 30–37. Todėl AI siunčiama schema be <c>null</c>:
/// nežinoma reikšmė žymima žyme, o atsakymas paverčiamas atgal į loginę schemą (<see cref="ExtractionSchemas.For"/>),
/// kurią saugo DB ir naudoja frontendas.
/// <list type="bullet">
/// <item>tekstas ir datos – tuščia eilutė <c>""</c>;</item>
/// <item>skaičiai – <c>-1</c> (neigiamų reikšmių schemose nėra);</item>
/// <item>taip / ne laukai – <c>"yes"</c> / <c>"no"</c> / <c>"unknown"</c>;</item>
/// <item>pasirinkimo (enum) laukai – papildoma reikšmė <c>"unknown"</c>.</item>
/// </list>
/// </summary>
public static class ExtractionWireFormat
{
    public const string Unknown = "unknown";
    private const string Yes = "yes";
    private const string No = "no";

    /// <summary>Paaiškinimas AI sistemos instrukcijai.</summary>
    public const string MarkerRules = """
        - The schema has no null values. When a value is missing, unreadable or ambiguous, write the unknown marker
          instead: "" (empty string) for text and date fields, -1 for numeric fields, and "unknown" for yes/no and
          choice fields. Where a field description says null, it means this unknown marker.
        """;

    /// <summary>Schema AI SDK formatu (savybė → JSON reikšmė), be jungtinių tipų.</summary>
    public static Dictionary<string, JsonElement> SchemaForApi(ContractCategory category) =>
        ToApi(ExtractionSchemas.For(category)).ToDictionary(p => p.Key, p => JsonSerializer.SerializeToElement(p.Value));

    /// <summary>AI atsakymas (su žymėmis) → loginė schema (su <c>null</c>).</summary>
    public static string FromApi(ContractCategory category, string json)
    {
        var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Rezultatas nėra JSON objektas.");
        Restore(ExtractionSchemas.For(category), root);
        return root.ToJsonString();
    }

    // ---------- Schema → AI ----------

    private static JsonObject ToApi(JsonObject schema)
    {
        if (schema["properties"] is JsonObject props)
        {
            var result = (JsonObject)schema.DeepClone();
            var apiProps = new JsonObject();
            foreach (var (key, value) in props) apiProps[key] = ToApi((JsonObject)value!);
            result["properties"] = apiProps;
            return result;
        }

        if (!IsNullable(schema, out var baseType)) return (JsonObject)schema.DeepClone();

        var leaf = (JsonObject)schema.DeepClone();
        if (schema["enum"] is JsonArray values)
        {
            leaf["type"] = "string";
            leaf["enum"] = new JsonArray(values.Where(v => v is not null)
                .Select(v => (JsonNode?)JsonValue.Create(v!.GetValue<string>()))
                .Append(JsonValue.Create(Unknown)).ToArray());
        }
        else if (baseType == "boolean")
        {
            leaf["type"] = "string";
            leaf["enum"] = new JsonArray(Yes, No, Unknown);
        }
        else
        {
            leaf["type"] = baseType;
        }
        return leaf;
    }

    // ---------- AI atsakymas → loginė schema ----------

    private static void Restore(JsonObject schema, JsonObject value)
    {
        if (schema["properties"] is not JsonObject props) return;
        foreach (var (key, propNode) in props)
        {
            var prop = (JsonObject)propNode!;
            var node = value[key];
            if (prop["properties"] is not null)
            {
                if (node is JsonObject child) Restore(prop, child);
                continue;
            }
            if (!IsNullable(prop, out var baseType) || node is not JsonValue v) continue;

            value[key] = (baseType, v.GetValueKind()) switch
            {
                ("boolean", JsonValueKind.String) => v.GetValue<string>() switch
                {
                    Yes => true,
                    No => false,
                    _ => null,
                },
                (_, JsonValueKind.String) when prop["enum"] is not null && v.GetValue<string>() == Unknown => null,
                ("string", JsonValueKind.String) when string.IsNullOrWhiteSpace(v.GetValue<string>()) => null,
                ("number" or "integer", JsonValueKind.Number) when v.GetValue<double>() < 0 => null,
                _ => v.DeepClone(),
            };
        }
    }

    /// <summary>Ar laukas loginėje schemoje gali būti <c>null</c> (<c>"type": [T, "null"]</c>); T – bazinis tipas.</summary>
    private static bool IsNullable(JsonObject schema, out string baseType)
    {
        baseType = "";
        if (schema["type"] is not JsonArray types) return false;
        var names = types.Select(t => t!.GetValue<string>()).ToList();
        if (!names.Remove("null") || names.Count != 1) return false;
        baseType = names[0];
        return true;
    }
}
