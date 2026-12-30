using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;

namespace SaskaituAgentas.Api.PriceSources;

/// <summary>
/// robots.txt taisyklės (RFC 9309): parenkama mūsų robotui skirta grupė (arba „*“), taikoma ilgiausia sutampanti
/// taisyklė, lygiu atveju laimi Allow. Palaikomi „*“ ir „$“.
/// </summary>
public static class RobotsTxt
{
    public static bool IsAllowed(string content, string productToken, string pathAndQuery)
    {
        var groups = Parse(content);
        var token = productToken.ToLowerInvariant();
        var rules = groups.Where(g => g.Agents.Any(a => a != "*" && token.Contains(a, StringComparison.Ordinal))).SelectMany(g => g.Rules).ToList();
        if (rules.Count == 0 && !groups.Any(g => g.Agents.Any(a => a != "*" && token.Contains(a, StringComparison.Ordinal))))
            rules = groups.Where(g => g.Agents.Contains("*")).SelectMany(g => g.Rules).ToList();

        (bool Allow, int Length)? best = null;
        foreach (var (allow, pattern) in rules)
        {
            if (pattern.Length == 0) continue; // „Disallow:“ be kelio – nieko nedraudžia
            if (!Matches(pattern, pathAndQuery)) continue;
            if (best is null || pattern.Length > best.Value.Length || (pattern.Length == best.Value.Length && allow))
                best = (allow, pattern.Length);
        }
        return best?.Allow ?? true;
    }

    private sealed record Group(List<string> Agents, List<(bool Allow, string Pattern)> Rules);

    private static List<Group> Parse(string content)
    {
        var groups = new List<Group>();
        Group? current = null;
        var lastWasAgent = false;
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Split('#', 2)[0].Trim();
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            var key = line[..colon].Trim().ToLowerInvariant();
            var value = line[(colon + 1)..].Trim();
            switch (key)
            {
                case "user-agent":
                    if (current is null || !lastWasAgent)
                    {
                        current = new Group([], []);
                        groups.Add(current);
                    }
                    current.Agents.Add(value.ToLowerInvariant());
                    lastWasAgent = true;
                    break;
                case "allow" or "disallow" when current is not null:
                    current.Rules.Add((key == "allow", value));
                    lastWasAgent = false;
                    break;
                default:
                    lastWasAgent = false;
                    break;
            }
        }
        return groups;
    }

    private static bool Matches(string pattern, string path)
    {
        var anchored = pattern.EndsWith('$');
        var body = anchored ? pattern[..^1] : pattern;
        if (!body.Contains('*')) return anchored ? path == body : path.StartsWith(body, StringComparison.Ordinal);
        var regex = "^" + string.Join(".*", body.Split('*').Select(Regex.Escape)) + (anchored ? "$" : "");
        return Regex.IsMatch(path, regex, RegexOptions.None, TimeSpan.FromMilliseconds(100));
    }
}

/// <summary>robots.txt gavimas su 24 val. talpykla kiekvienam serveriui.</summary>
public class RobotsTxtChecker(IHttpClientFactory httpFactory, TimeProvider clock, ILogger<RobotsTxtChecker> logger)
{
    private readonly ConcurrentDictionary<string, (DateTimeOffset At, string? Content, bool Unreachable)> cache = new();

    public async Task<bool> IsAllowedAsync(Uri url, string productToken, CancellationToken ct)
    {
        var origin = url.GetLeftPart(UriPartial.Authority);
        if (!cache.TryGetValue(origin, out var entry) || entry.At.AddHours(24) < clock.GetUtcNow())
        {
            entry = await FetchAsync(origin, ct);
            cache[origin] = entry;
        }
        if (entry.Unreachable) return false; // RFC 9309: nepasiekiamas (5xx, tinklo klaida) – laikoma, kad viskas draudžiama
        return entry.Content is null || RobotsTxt.IsAllowed(entry.Content, productToken, url.PathAndQuery);
    }

    private async Task<(DateTimeOffset, string?, bool)> FetchAsync(string origin, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        try
        {
            using var http = httpFactory.CreateClient(PriceImportService.HttpClientName);
            using var response = await http.GetAsync(origin + "/robots.txt", ct);
            if (response.IsSuccessStatusCode) return (now, await response.Content.ReadAsStringAsync(ct), false);
            // 4xx – robots.txt nėra (RFC 9309: leidžiama viskas); 5xx – nepasiekiamas.
            return (int)response.StatusCode is >= 400 and < 500 ? (now, null, false) : (now, null, true);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Nepavyko gauti {Origin}/robots.txt", origin);
            return (now, null, true);
        }
    }

    public static bool IsNotFound(HttpStatusCode status) => status is HttpStatusCode.NotFound or HttpStatusCode.Gone;
}
