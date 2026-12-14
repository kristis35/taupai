using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using SaskaituAgentas.Api.Extraction;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Storage;

namespace SaskaituAgentas.Api.Tests.Integration;

/// <summary>
/// API su tikra PostgreSQL DB (kiekvienam testų klasės rinkiniui – atskira laikina DB, migracijos pritaikomos
/// paleidžiant). Bazinė prisijungimo eilutė – <c>TEST_DATABASE</c> (numatytai vietinis PostgreSQL kaip
/// <c>infrastructure/docker/docker-compose.yml</c>). AI ir antivirusinė programa pakeičiamos netikromis.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@test.lt";

    private static readonly string BaseConnection = Environment.GetEnvironmentVariable("TEST_DATABASE")
        ?? "Host=localhost;Port=5432;Username=saskaitu_agentas;Password=saskaitu_agentas";

    private readonly string database = $"sa_test_{Guid.NewGuid():N}";
    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), "sa-tests", Guid.NewGuid().ToString("N"));

    public FakeAiExtractor Ai { get; } = new();
    public FakeVirusScanner Scanner { get; } = new();

    /// <summary>Kainų šaltinių HTTP atsakymai (NEXT-04) pagal adresą.</summary>
    public FakeHttpHandler PriceSourcesHttp { get; } = new();

    /// <summary>Papildomi nustatymai konkrečiam testų rinkiniui (pvz. maži užklausų limitai).</summary>
    protected virtual IDictionary<string, string?> ExtraSettings => new Dictionary<string, string?>();

    public string ConnectionString => new NpgsqlConnectionStringBuilder(BaseConnection) { Database = database }.ConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = ConnectionString,
            ["Database:MigrateOnStartup"] = "true",
            ["Jwt:SigningKey"] = "integration-tests-signing-key-0123456789abcdef",
            ["SessionCookies:Secure"] = "false",
            ["Cors:AllowedOrigins"] = "http://localhost:3000",
            ["Admin:Emails"] = AdminEmail,
            ["Documents:StoragePath"] = Path.Combine(StoragePath, "documents"),
            ["DataProtection:KeysPath"] = Path.Combine(StoragePath, "keys"),
            ["Ai:ApiKey"] = "test-key",
            ["Ai:PollInterval"] = "00:00:01",
            ["Ai:RetryBaseDelay"] = "00:00:01",
            ["RateLimiting:AuthPermitsPerMinute"] = "10000",
            ["RateLimiting:AuthStrictPermitsPerMinute"] = "10000",
            ["RateLimiting:UploadsPer10Minutes"] = "1000",
            ["RateLimiting:ExpensivePer10Minutes"] = "1000",
            ["RateLimiting:GlobalPermitsPerMinute"] = "100000",
            ["Retention:Enabled"] = "false",
            ["Payments:WorkerEnabled"] = "false",
            ["Reports:WorkerEnabled"] = "false",
            ["PriceSources:WorkerEnabled"] = "false",
            ["PriceSources:AllowInsecureHttp"] = "true",
            ["PriceSources:EntsoeSecurityToken"] = "test-token",
        };
        foreach (var (key, value) in ExtraSettings) settings[key] = value;
        foreach (var (key, value) in settings) builder.UseSetting(key, value);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDocumentAiExtractor>();
            services.AddSingleton<IDocumentAiExtractor>(Ai);
            services.RemoveAll<IVirusScanner>();
            services.AddSingleton<IVirusScanner>(Scanner);
            services.AddHttpClient(SaskaituAgentas.Api.PriceSources.PriceImportService.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => PriceSourcesHttp);
        });
    }

    public async ValueTask InitializeAsync()
    {
        await using var conn = new NpgsqlConnection(BaseConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", conn);
        await cmd.ExecuteNonQueryAsync();
        _ = Server; // paleidžia API (ir migracijas)
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(BaseConnection);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)", conn);
        await cmd.ExecuteNonQueryAsync();
        if (Directory.Exists(StoragePath)) Directory.Delete(StoragePath, recursive: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Naršyklę imituojantis klientas: slapukai išsaugomi, siunčiama leidžiama <c>Origin</c> antraštė.</summary>
    public ApiClient NewClient()
    {
        var http = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true, AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add("Origin", "http://localhost:3000");
        return new ApiClient(http);
    }
}

public class ApiClient(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public HttpClient Http => http;
    public Guid UserId { get; private set; }
    public Guid HouseholdId { get; private set; }
    public string Email { get; private set; } = "";
    public const string Password = "Slaptazodis123!";

    public async Task<ApiClient> RegisterAsync(string? email = null, string name = "Jonas Jonaitis")
    {
        Email = email ?? $"user-{Guid.NewGuid():N}@test.lt";
        var response = await http.PostAsJsonAsync("/api/auth/register",
            new { email = Email, password = Password, fullName = name, acceptTerms = true });
        await Expect(response, HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<JsonObject>();
        UserId = Guid.Parse(body!["user"]!["id"]!.GetValue<string>());
        HouseholdId = Guid.Parse(body["user"]!["householdId"]!.GetValue<string>());
        return this;
    }

    public async Task<HttpResponseMessage> LoginAsync(string? password = null) =>
        await http.PostAsJsonAsync("/api/auth/login", new { email = Email, password = password ?? Password });

    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);
    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => http.PostAsJsonAsync(url, body ?? new { }, Json);
    public Task<HttpResponseMessage> PutAsync(string url, object body) => http.PutAsJsonAsync(url, body, Json);
    public Task<HttpResponseMessage> DeleteAsync(string url, object? body = null) =>
        http.SendAsync(new HttpRequestMessage(HttpMethod.Delete, url) { Content = body is null ? null : JsonContent.Create(body, options: Json) });

    public async Task<JsonObject> GetJsonAsync(string url)
    {
        var response = await http.GetAsync(url);
        await Expect(response, HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    public async Task<JsonObject> CreateContractAsync(ContractCategory category = ContractCategory.Mobile, decimal monthly = 25m,
        string provider = "Telia", string? plan = "Senas planas")
    {
        var response = await PostAsync($"/api/households/{HouseholdId}/contracts",
            new { category, providerName = provider, planName = plan, monthlyCost = monthly });
        await Expect(response, HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!;
    }

    public async Task<HttpResponseMessage> UploadAsync(byte[] content, string fileName, Guid? contractId = null, string type = "Bill")
    {
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(content), "file", fileName);
        form.Add(new StringContent(type), "type");
        if (contractId is { } id) form.Add(new StringContent(id.ToString()), "contractId");
        return await http.PostAsync($"/api/households/{HouseholdId}/documents", form);
    }

    public static async Task Expect(HttpResponseMessage response, HttpStatusCode status)
    {
        if (response.StatusCode != status)
            Assert.Fail($"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery}: " +
                        $"tikėtasi {(int)status}, gauta {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}

/// <summary>Netikras AI: grąžina loginės schemos rezultatą su nurodytomis reikšmėmis.</summary>
public class FakeAiExtractor : IDocumentAiExtractor
{
    public int Calls;
    public Func<AiExtractionInput, JsonObject>? Override { get; set; }

    public Task<AiExtractionOutput> ExtractAsync(AiExtractionInput input, CancellationToken ct = default)
    {
        Interlocked.Increment(ref Calls);
        var result = Override?.Invoke(input) ?? SampleResult(input.Category);
        return Task.FromResult(new AiExtractionOutput(result.ToJsonString(), "fake-model", 1000, 200));
    }

    /// <summary>Visi schemos laukai <c>null</c>, išskyrus pagrindinius sąskaitos duomenis.</summary>
    public static JsonObject SampleResult(ContractCategory category, string provider = "Bitė", decimal monthly = 14.99m)
    {
        var result = Empty(ExtractionSchemas.For(category));
        result["documentKind"] = "bill";
        result["matchesCategory"] = true;
        result["provider"]!["name"] = provider;
        result["planName"] = "Neribotas 5G";
        result["pricing"]!["monthlyCost"] = monthly;
        result["pricing"]!["currency"] = "EUR";
        result["confidence"] = "high";
        return result;
    }

    private static JsonObject Empty(JsonObject schema)
    {
        var obj = new JsonObject();
        foreach (var (key, value) in (JsonObject)schema["properties"]!)
        {
            var prop = (JsonObject)value!;
            obj[key] = prop["properties"] is not null
                ? Empty(prop)
                : prop["type"]?.GetValueKind() == JsonValueKind.String && prop["type"]!.GetValue<string>() == "array"
                    ? new JsonArray()
                    : prop["type"]?.GetValueKind() == JsonValueKind.String && prop["type"]!.GetValue<string>() == "boolean"
                        ? false
                        : prop["enum"] is JsonArray values && prop["type"]?.GetValueKind() == JsonValueKind.String
                            ? values[0]!.DeepClone()
                            : null;
        }
        return obj;
    }
}

public class FakeVirusScanner : IVirusScanner
{
    public ScanVerdict Verdict { get; set; } = ScanVerdict.Clean;
    public bool Enabled => true;

    public Task<ScanResult> ScanAsync(Stream content, CancellationToken ct = default) => Task.FromResult(Verdict switch
    {
        ScanVerdict.Infected => new ScanResult(ScanVerdict.Infected, "Eicar-Test-Signature"),
        ScanVerdict.Unavailable => new ScanResult(ScanVerdict.Unavailable, Error: "down"),
        _ => ScanResult.Clean,
    });
}

/// <summary>Netikras HTTP: atsakymai pagal adreso pradžią; kitiems – 404.</summary>
public class FakeHttpHandler : HttpMessageHandler
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (HttpStatusCode Status, string Body, string ContentType)> responses = new();
    public System.Collections.Concurrent.ConcurrentQueue<Uri> Requests { get; } = new();

    public void Set(string urlPrefix, string body, HttpStatusCode status = HttpStatusCode.OK, string contentType = "application/json") =>
        responses[urlPrefix] = (status, body, contentType);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Enqueue(request.RequestUri!);
        var url = request.RequestUri!.ToString();
        var match = responses.Where(r => url.StartsWith(r.Key, StringComparison.Ordinal)).OrderByDescending(r => r.Key.Length).FirstOrDefault();
        if (match.Key is null) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
        return Task.FromResult(new HttpResponseMessage(match.Value.Status)
        {
            Content = new StringContent(match.Value.Body, System.Text.Encoding.UTF8, match.Value.ContentType),
        });
    }
}
