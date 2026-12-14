using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Data;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Offers;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.PriceSources;

public class PriceSourceSettings
{
    public const string Section = "PriceSources";

    /// <summary>Periodinis tikrinimas (kas valandą žiūrima, kurių šaltinių laikas).</summary>
    public bool WorkerEnabled { get; set; } = true;

    /// <summary>Robotą identifikuojantis User-Agent (su kontaktiniu puslapiu). Pagal pirmą žodį tikrinamas robots.txt.</summary>
    [Required] public string UserAgent { get; set; } = "SaskaituAgentasBot/1.0 (+https://saskaituagentas.lt/robotas)";

    /// <summary>ENTSO-E Transparency Platform API raktas (securityToken). Gaunamas nemokamai užsiregistravus.</summary>
    public string? EntsoeSecurityToken { get; set; }

    /// <summary>Leisti http:// šaltinius (tik testams ir vietinei aplinkai).</summary>
    public bool AllowInsecureHttp { get; set; }

    [Range(1024, 50 * 1024 * 1024)] public int MaxResponseBytes { get; set; } = 10 * 1024 * 1024;

    /// <summary>PVM tarifas biržos kainai (biržos kaina – be PVM).</summary>
    [Range(0, 100)] public decimal ElectricityVatPercent { get; set; } = 21m;

    public string ProductToken => UserAgent.Split('/', ' ')[0];
}

// ---------- DTO ----------

public record PriceSourceResponse(
    Guid Id, string Name, PriceSourceKind Kind, string Url, Guid? ProviderId, string? ProviderName,
    PriceSourcePermission Permission, string PermissionNote, bool IsEnabled, bool AutoApply, int IntervalHours,
    DateTimeOffset? LastRunAt, PriceImportStatus? LastStatus, string? LastError, int PendingProposals)
{
    public static PriceSourceResponse From(PriceSource s, int pending) => new(
        s.Id, s.Name, s.Kind, s.Url, s.ProviderId, s.Provider?.Name, s.Permission, s.PermissionNote, s.IsEnabled, s.AutoApply,
        s.IntervalHours, s.LastRunAt, s.LastStatus, s.LastError, pending);
}

public record UpsertPriceSourceRequest(
    [Required, StringLength(200, MinimumLength = 2)] string Name,
    [Required] PriceSourceKind Kind,
    [Required, StringLength(500), Url] string Url,
    Guid? ProviderId,
    [Required] PriceSourcePermission Permission,
    /// <summary>Kuo remiantis leidžiama: sąlygų nuoroda, sutarties numeris ar pan.</summary>
    [Required, StringLength(1000, MinimumLength = 10)] string PermissionNote,
    bool IsEnabled = true,
    bool AutoApply = false,
    [Range(1, 24 * 31)] int IntervalHours = 24);

public record PriceImportRunResponse(
    Guid Id, Guid PriceSourceId, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt, PriceImportStatus Status,
    int ItemCount, int ProposalCount, IReadOnlyList<string> Warnings, string? Error);

public record PriceProposalResponse(
    Guid Id, Guid PriceSourceId, string SourceName, Guid ServicePlanId, string PlanName, string ProviderName, ContractCategory Category,
    DateOnly ValidFrom, DateOnly? ValidTo, decimal MonthlyFee, decimal? EnergyPricePerKwh, decimal? DiscountedMonthlyFee,
    int? DiscountMonths, decimal? OneTimeFee, decimal? CurrentMonthlyFee, decimal? CurrentEnergyPricePerKwh, string? Explanation,
    string SourceUrl, PriceProposalStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? DecidedAt);

public record MarketPriceResponse(string Area, DateOnly Month, decimal AveragePriceEurMwh, int PointCount, bool IsComplete, DateTimeOffset UpdatedAt);

// ---------- Paslauga ----------

public interface IPriceImportService
{
    Task<IReadOnlyList<PriceSourceResponse>> ListSourcesAsync(CancellationToken ct = default);
    Task<ServiceResult<PriceSourceResponse>> CreateSourceAsync(UpsertPriceSourceRequest request, CancellationToken ct = default);
    Task<ServiceResult<PriceSourceResponse>> UpdateSourceAsync(Guid id, UpsertPriceSourceRequest request, CancellationToken ct = default);
    Task<bool> DeleteSourceAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<PriceImportRunResponse>> ListRunsAsync(Guid sourceId, CancellationToken ct = default);
    Task<ServiceResult<PriceImportRunResponse>> RunAsync(Guid sourceId, Guid? userId, CancellationToken ct = default);
    Task<int> RunDueAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PriceProposalResponse>> ListProposalsAsync(PriceProposalStatus? status, CancellationToken ct = default);
    Task<ServiceResult<PriceProposalResponse>> ApplyProposalAsync(Guid id, Guid? userId, CancellationToken ct = default);
    Task<ServiceResult<PriceProposalResponse>> RejectProposalAsync(Guid id, Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<MarketPriceResponse>> ListMarketPricesAsync(CancellationToken ct = default);
}

/// <summary>
/// Automatinis kainoraščių gavimas iš leidžiamų šaltinių (NEXT-04). Kiekvienam šaltiniui privalomas leidimo
/// pagrindas; prieš kiekvieną užklausą tikrinamas robots.txt; naudojamas identifikuojantis User-Agent ir sąlyginės
/// HTTP užklausos. Kainų pokyčiai tampa pasiūlymais, kuriuos patvirtina administratorius.
/// </summary>
public class PriceImportService(
    AppDbContext db,
    IHttpClientFactory httpFactory,
    RobotsTxtChecker robots,
    IOptions<PriceSourceSettings> options,
    TimeProvider clock,
    ILogger<PriceImportService> logger) : IPriceImportService
{
    public const string HttpClientName = "price-sources";

    /// <summary>LT prekybos zona ENTSO-E (EIC kodas).</summary>
    public const string LithuaniaEic = "10YLT-1001A0008Q";

    private static readonly JsonSerializerOptions Json = JsonSerializerOptions.Web;
    private PriceSourceSettings Settings => options.Value;

    // ---------- Šaltiniai ----------

    public async Task<IReadOnlyList<PriceSourceResponse>> ListSourcesAsync(CancellationToken ct = default)
    {
        var sources = await db.Set<PriceSource>().AsNoTracking().Include(s => s.Provider).OrderBy(s => s.Name).ToListAsync(ct);
        var pending = await db.Set<PriceChangeProposal>().Where(p => p.Status == PriceProposalStatus.Pending)
            .GroupBy(p => p.PriceSourceId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        return sources.Select(s => PriceSourceResponse.From(s, pending.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<ServiceResult<PriceSourceResponse>> CreateSourceAsync(UpsertPriceSourceRequest request, CancellationToken ct = default)
    {
        var source = new PriceSource { Id = Guid.CreateVersion7(), Name = "", Url = "", PermissionNote = "" };
        if (await ApplyAsync(source, request, ct) is { } error) return ServiceResult<PriceSourceResponse>.Fail(ServiceError.Validation, error);
        db.Add(source);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Sukurtas kainų šaltinis {SourceId} ({Kind}, {Permission})", source.Id, source.Kind, source.Permission);
        return ServiceResult<PriceSourceResponse>.Ok(PriceSourceResponse.From(source, 0));
    }

    public async Task<ServiceResult<PriceSourceResponse>> UpdateSourceAsync(Guid id, UpsertPriceSourceRequest request, CancellationToken ct = default)
    {
        var source = await db.Set<PriceSource>().Include(s => s.Provider).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (source is null) return ServiceResult<PriceSourceResponse>.Fail(ServiceError.NotFound, "Šaltinis nerastas.");
        var urlChanged = source.Url != request.Url.Trim();
        if (await ApplyAsync(source, request, ct) is { } error) return ServiceResult<PriceSourceResponse>.Fail(ServiceError.Validation, error);
        if (urlChanged) source.ETag = source.LastModified = source.LastContentHash = null;
        await db.SaveChangesAsync(ct);
        var pending = await db.Set<PriceChangeProposal>().CountAsync(p => p.PriceSourceId == id && p.Status == PriceProposalStatus.Pending, ct);
        return ServiceResult<PriceSourceResponse>.Ok(PriceSourceResponse.From(source, pending));
    }

    public async Task<bool> DeleteSourceAsync(Guid id, CancellationToken ct = default) =>
        await db.Set<PriceSource>().Where(s => s.Id == id).ExecuteDeleteAsync(ct) > 0;

    private async Task<string?> ApplyAsync(PriceSource s, UpsertPriceSourceRequest r, CancellationToken ct)
    {
        if (!Uri.TryCreate(r.Url.Trim(), UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (Settings.AllowInsecureHttp && uri.Scheme == Uri.UriSchemeHttp)))
            return "Šaltinio adresas turi būti https://.";
        if (!string.IsNullOrEmpty(uri.UserInfo)) return "Adrese negali būti prisijungimo duomenų.";
        if (r.Kind == PriceSourceKind.EntsoeDayAhead)
        {
            if (r.ProviderId is not null) return "Biržos kainų šaltinis nesiejamas su teikėju.";
            if (r.Permission != PriceSourcePermission.OfficialApi) return "ENTSO-E – oficiali API: pasirinkite leidimo pagrindą „OfficialApi“.";
        }
        else
        {
            if (r.ProviderId is not { } pid || !await db.Providers.AnyAsync(p => p.Id == pid, ct))
                return "Kainoraščio srautui pasirinkite teikėją.";
        }

        s.Name = r.Name.Trim();
        s.Kind = r.Kind;
        s.Url = uri.ToString();
        s.ProviderId = r.ProviderId;
        s.Permission = r.Permission;
        s.PermissionNote = r.PermissionNote.Trim();
        s.IsEnabled = r.IsEnabled;
        s.AutoApply = r.AutoApply;
        s.IntervalHours = r.IntervalHours;
        return null;
    }

    public async Task<IReadOnlyList<PriceImportRunResponse>> ListRunsAsync(Guid sourceId, CancellationToken ct = default) =>
        (await db.Set<PriceImportRun>().AsNoTracking().Where(r => r.PriceSourceId == sourceId)
            .OrderByDescending(r => r.StartedAt).Take(30).ToListAsync(ct)).Select(ToResponse).ToList();

    // ---------- Nuskaitymas ----------

    public async Task<int> RunDueAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var sources = await db.Set<PriceSource>().AsNoTracking().Where(s => s.IsEnabled).ToListAsync(ct);
        var count = 0;
        foreach (var source in sources.Where(s => s.IsDue(now)))
        {
            await RunAsync(source.Id, null, ct);
            count++;
        }
        return count;
    }

    public async Task<ServiceResult<PriceImportRunResponse>> RunAsync(Guid sourceId, Guid? userId, CancellationToken ct = default)
    {
        var source = await db.Set<PriceSource>().FirstOrDefaultAsync(s => s.Id == sourceId, ct);
        if (source is null) return ServiceResult<PriceImportRunResponse>.Fail(ServiceError.NotFound, "Šaltinis nerastas.");

        var run = new PriceImportRun
        {
            Id = Guid.CreateVersion7(), PriceSourceId = source.Id, StartedAt = clock.GetUtcNow(), TriggeredByUserId = userId,
            Status = PriceImportStatus.Failed,
        };
        db.Add(run);
        var warnings = new List<string>();
        try
        {
            switch (source.Kind)
            {
                case PriceSourceKind.EntsoeDayAhead:
                    await RunEntsoeAsync(source, run, warnings, ct);
                    break;
                default:
                    await RunFeedAsync(source, run, warnings, ct);
                    break;
            }
        }
        catch (Exception e) when (e is HttpRequestException or FormatException or JsonException or System.Xml.XmlException
                                      or InvalidOperationException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            run.Status = PriceImportStatus.Failed;
            run.Error = Truncate(e.Message, 1000);
            logger.LogWarning(e, "Kainų šaltinio {SourceId} nuskaitymas nepavyko", source.Id);
        }

        run.FinishedAt = clock.GetUtcNow();
        run.WarningsJson = warnings.Count == 0 ? null : JsonSerializer.Serialize(warnings.Take(100), Json);
        source.LastRunAt = run.StartedAt;
        source.LastStatus = run.Status;
        source.LastError = run.Error;
        await db.SaveChangesAsync(ct);
        return ServiceResult<PriceImportRunResponse>.Ok(ToResponse(run));
    }

    /// <summary>Gauna turinį: robots.txt patikra, sąlyginė užklausa, dydžio riba. Null – turinys nepasikeitė.</summary>
    private async Task<string?> FetchAsync(PriceSource source, Uri url, PriceImportRun run, bool conditional, CancellationToken ct)
    {
        if (!await robots.IsAllowedAsync(url, Settings.ProductToken, ct))
        {
            run.Status = PriceImportStatus.BlockedByRobots;
            run.Error = $"{url.Host} robots.txt draudžia automatinę prieigą prie šio adreso (arba robots.txt nepasiekiamas).";
            return null;
        }

        using var http = httpFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (conditional && source.ETag is { } etag) request.Headers.TryAddWithoutValidation("If-None-Match", etag);
        if (conditional && source.LastModified is { } modified) request.Headers.TryAddWithoutValidation("If-Modified-Since", modified);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode == System.Net.HttpStatusCode.NotModified)
        {
            run.Status = PriceImportStatus.Unchanged;
            return null;
        }
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Šaltinis grąžino HTTP {(int)response.StatusCode}.");
        if (response.Content.Headers.ContentLength > Settings.MaxResponseBytes)
            throw new InvalidOperationException("Atsakymas per didelis.");

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var limited = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (limited.Length + read > Settings.MaxResponseBytes) throw new InvalidOperationException("Atsakymas per didelis.");
            limited.Write(buffer, 0, read);
        }
        var content = Encoding.UTF8.GetString(limited.ToArray());

        var hash = Convert.ToHexStringLower(SHA256.HashData(limited.ToArray()));
        if (conditional && hash == source.LastContentHash)
        {
            run.Status = PriceImportStatus.Unchanged;
            return null;
        }
        if (conditional)
        {
            source.ETag = response.Headers.ETag?.ToString();
            source.LastModified = response.Content.Headers.LastModified?.ToString("R");
            source.LastContentHash = hash;
        }
        return content;
    }

    private async Task RunFeedAsync(PriceSource source, PriceImportRun run, List<string> warnings, CancellationToken ct)
    {
        var content = await FetchAsync(source, new Uri(source.Url), run, conditional: true, ct);
        if (content is null) return;

        var parsed = source.Kind == PriceSourceKind.CsvFeed ? PriceFeedParsers.ParseCsv(content) : PriceFeedParsers.ParseJson(content);
        warnings.AddRange(parsed.Warnings);
        run.ItemCount = parsed.Items.Count;

        var today = LocalCalendar.Today(clock);
        var plans = await db.ServicePlans.Include(p => p.PriceVersions).Where(p => p.ProviderId == source.ProviderId).ToListAsync(ct);
        foreach (var item in parsed.Items)
        {
            var plan = (item.ExternalId is { } ext ? plans.FirstOrDefault(p => p.ExternalId == ext) : null)
                ?? (item.Name is { } name ? plans.FirstOrDefault(p => string.Equals(p.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) : null);
            if (plan is null)
            {
                warnings.Add($"Planas „{item.Name ?? item.ExternalId}“ kataloge nerastas – nustatykite plano išorinį ID arba sukurkite planą.");
                continue;
            }
            var validFrom = item.ValidFrom ?? today;
            if (item.ValidTo is { } to && to < validFrom)
            {
                warnings.Add($"„{plan.Name}“: galiojimo pabaiga ankstesnė už pradžią – praleista.");
                continue;
            }
            if (item.ValidTo is { } past && past < today) continue; // jau negaliojanti kaina
            if (await ProposeAsync(source, run, plan, validFrom, item.ValidTo, item.MonthlyFee, item.EnergyPricePerKwh,
                    item.DiscountedMonthlyFee, item.DiscountMonths, item.OneTimeFee, null, item.Url ?? source.Url, ct))
                run.ProposalCount++;
        }
        run.Status = PriceImportStatus.Succeeded;
    }

    private async Task RunEntsoeAsync(PriceSource source, PriceImportRun run, List<string> warnings, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(Settings.EntsoeSecurityToken))
            throw new InvalidOperationException("Nenurodytas ENTSO-E API raktas (PriceSources:EntsoeSecurityToken).");

        // Praėjęs ir einamasis mėnuo (Vilniaus laiku): praėjusiam mėnesiui apskaičiuojamas galutinis vidurkis.
        var today = LocalCalendar.Today(clock);
        var thisMonth = new DateOnly(today.Year, today.Month, 1);
        var from = thisMonth.AddMonths(-1);
        var periodStart = LocalCalendar.StartOfDayUtc(from);
        var periodEnd = LocalCalendar.StartOfDayUtc(today.AddDays(2));
        var query = $"documentType=A44&in_Domain={LithuaniaEic}&out_Domain={LithuaniaEic}"
            + $"&periodStart={periodStart:yyyyMMddHHmm}&periodEnd={periodEnd:yyyyMMddHHmm}";
        var url = new Uri($"{source.Url.TrimEnd('?')}?{query}&securityToken={Uri.EscapeDataString(Settings.EntsoeSecurityToken)}");

        // Raktas – užklausos parametras: nekaupiame ETag (kas kartą kitas laikotarpis) ir nerašome adreso į žurnalą.
        var content = await FetchAsync(source, url, run, conditional: false, ct);
        if (content is null) return;
        var points = PriceFeedParsers.ParseEntsoe(content);
        run.ItemCount = points.Count;

        foreach (var month in new[] { from, thisMonth })
        {
            var monthStart = LocalCalendar.StartOfDayUtc(month);
            var monthEnd = LocalCalendar.StartOfDayUtc(month.AddMonths(1));
            var inMonth = points.Where(p => p.Start >= monthStart && p.Start < monthEnd).ToList();
            if (inMonth.Count == 0) continue;
            // Laiku sveriamas vidurkis (valandos ir 15 min. intervalai gali maišytis).
            var weighted = inMonth.Sum(p => p.PriceEurMwh * (decimal)p.Resolution.TotalMinutes) / inMonth.Sum(p => (decimal)p.Resolution.TotalMinutes);
            var complete = month < thisMonth && inMonth.Sum(p => p.Resolution.TotalHours) >= (monthEnd - monthStart).TotalHours - 1;

            var row = await db.Set<MarketPriceMonth>().FirstOrDefaultAsync(m => m.Area == "LT" && m.Month == month, ct);
            if (row is null)
            {
                row = new MarketPriceMonth { Id = Guid.CreateVersion7(), Area = "LT", Month = month };
                db.Add(row);
            }
            row.AveragePriceEurMwh = Math.Round(weighted, 2);
            row.PointCount = inMonth.Count;
            row.IsComplete = complete;
            row.PriceSourceId = source.Id;
            if (month < thisMonth && !complete) warnings.Add($"{month:yyyy-MM}: trūksta duomenų ({inMonth.Count} intervalų).");
        }
        await db.SaveChangesAsync(ct);

        // Biržos planai: kWh kaina pagal paskutinio pilno mėnesio vidurkį (įvertis ateinantiems mėnesiams).
        var latest = await db.Set<MarketPriceMonth>().Where(m => m.Area == "LT" && m.IsComplete).OrderByDescending(m => m.Month).FirstOrDefaultAsync(ct);
        if (latest is null) { run.Status = PriceImportStatus.Succeeded; return; }
        var plans = await db.ServicePlans.Include(p => p.PriceVersions)
            .Where(p => p.ElectricityPricing == ElectricityPricing.Exchange && p.ExchangeAddOnPerKwh != null && p.IsActive).ToListAsync(ct);
        var vat = 1 + Settings.ElectricityVatPercent / 100m;
        foreach (var plan in plans)
        {
            var current = plan.PriceVersions.FirstOrDefault(v => v.CoversDate(thisMonth))
                          ?? plan.PriceVersions.Where(v => v.ValidFrom <= thisMonth).MaxBy(v => v.ValidFrom);
            var kwh = Math.Round(latest.AveragePriceEurMwh / 1000m * vat + plan.ExchangeAddOnPerKwh!.Value, 4, MidpointRounding.AwayFromZero);
            var explanation = $"Biržos (LT) vidurkis {latest.Month:yyyy-MM}: {latest.AveragePriceEurMwh:0.00} €/MWh × {vat:0.00} (PVM) "
                + $"+ {plan.ExchangeAddOnPerKwh:0.0000} €/kWh priedas = {kwh:0.0000} €/kWh. Įvertis – faktinė kaina priklausys nuo to mėnesio biržos.";
            if (await ProposeAsync(source, run, plan, thisMonth, null, current?.MonthlyFee ?? 0, kwh, null, null, null, explanation,
                    "https://transparency.entsoe.eu/", ct))
                run.ProposalCount++;
        }
        run.Status = PriceImportStatus.Succeeded;
    }

    /// <summary>Sukuria pasiūlymą, jei kaina skiriasi nuo katalogo tą dieną. true – sukurta (arba iškart pritaikyta).</summary>
    private async Task<bool> ProposeAsync(
        PriceSource source, PriceImportRun run, ServicePlan plan, DateOnly validFrom, DateOnly? validTo, decimal monthlyFee,
        decimal? kwh, decimal? discounted, int? discountMonths, decimal? oneTime, string? explanation, string sourceUrl, CancellationToken ct)
    {
        var current = plan.PriceVersions.FirstOrDefault(v => v.CoversDate(validFrom));
        if (current is not null && current.MonthlyFee == monthlyFee && current.EnergyPricePerKwh == kwh
            && current.DiscountedMonthlyFee == discounted && current.DiscountMonths == discountMonths
            && (oneTime is null || current.OneTimeFee == oneTime))
        {
            // Kaina ta pati – tik pažymime, kad patikrinta.
            current.CheckedAt = LocalCalendar.Today(clock);
            return false;
        }

        var duplicate = await db.Set<PriceChangeProposal>().AnyAsync(p => p.ServicePlanId == plan.Id && p.Status == PriceProposalStatus.Pending
            && p.ValidFrom == validFrom && p.MonthlyFee == monthlyFee && p.EnergyPricePerKwh == kwh
            && p.DiscountedMonthlyFee == discounted && p.DiscountMonths == discountMonths && p.OneTimeFee == oneTime, ct);
        if (duplicate) return false;

        await db.Set<PriceChangeProposal>()
            .Where(p => p.ServicePlanId == plan.Id && p.Status == PriceProposalStatus.Pending && p.ValidFrom == validFrom)
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, PriceProposalStatus.Superseded), ct);

        var proposal = new PriceChangeProposal
        {
            Id = Guid.CreateVersion7(),
            PriceSourceId = source.Id,
            PriceImportRunId = run.Id,
            ServicePlanId = plan.Id,
            ValidFrom = validFrom,
            ValidTo = validTo,
            MonthlyFee = monthlyFee,
            EnergyPricePerKwh = kwh,
            DiscountedMonthlyFee = discounted,
            DiscountMonths = discountMonths,
            OneTimeFee = oneTime,
            CurrentMonthlyFee = current?.MonthlyFee,
            CurrentEnergyPricePerKwh = current?.EnergyPricePerKwh,
            Explanation = explanation,
            SourceUrl = Truncate(sourceUrl, 500),
        };
        db.Add(proposal);
        await db.SaveChangesAsync(ct);
        if (source.AutoApply) await ApplyProposalAsync(proposal.Id, null, ct);
        return true;
    }

    // ---------- Pasiūlymai ----------

    public async Task<IReadOnlyList<PriceProposalResponse>> ListProposalsAsync(PriceProposalStatus? status, CancellationToken ct = default)
    {
        var query = db.Set<PriceChangeProposal>().AsNoTracking().Include(p => p.PriceSource).Include(p => p.ServicePlan!).ThenInclude(p => p.Provider).AsQueryable();
        if (status is { } st) query = query.Where(p => p.Status == st);
        return (await query.OrderByDescending(p => p.CreatedAt).Take(200).ToListAsync(ct)).Select(ToResponse).ToList();
    }

    /// <summary>
    /// Patvirtina: sukuria kainos versiją nuo <c>ValidFrom</c>. Tą dieną galiojusi versija baigiama dieną prieš; tą pačią
    /// dieną prasidedanti – pakeičiama; vėlesnė (jau žinoma) versija apriboja naujosios pabaigą.
    /// </summary>
    public async Task<ServiceResult<PriceProposalResponse>> ApplyProposalAsync(Guid id, Guid? userId, CancellationToken ct = default)
    {
        var proposal = await db.Set<PriceChangeProposal>().Include(p => p.PriceSource).Include(p => p.ServicePlan!).ThenInclude(p => p.Provider)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (proposal?.ServicePlan is null) return ServiceResult<PriceProposalResponse>.Fail(ServiceError.NotFound, "Pasiūlymas nerastas.");
        if (proposal.Status != PriceProposalStatus.Pending)
            return ServiceResult<PriceProposalResponse>.Fail(ServiceError.Conflict, "Pasiūlymas jau išspręstas.");

        var versions = await db.PlanPriceVersions.Where(v => v.ServicePlanId == proposal.ServicePlanId).OrderBy(v => v.ValidFrom).ToListAsync(ct);
        var from = proposal.ValidFrom;
        var to = proposal.ValidTo;

        var same = versions.FirstOrDefault(v => v.ValidFrom == from);
        if (same is not null) db.PlanPriceVersions.Remove(same);
        foreach (var earlier in versions.Where(v => v.ValidFrom < from && v.CoversDate(from)))
            earlier.ValidTo = from.AddDays(-1);
        var next = versions.Where(v => v.ValidFrom > from && v != same).MinBy(v => v.ValidFrom);
        if (next is not null && (to is null || to >= next.ValidFrom)) to = next.ValidFrom.AddDays(-1);

        var version = new PlanPriceVersion
        {
            Id = Guid.CreateVersion7(),
            ServicePlanId = proposal.ServicePlanId,
            ValidFrom = from,
            ValidTo = to,
            MonthlyFee = proposal.MonthlyFee,
            EnergyPricePerKwh = proposal.EnergyPricePerKwh,
            DiscountedMonthlyFee = proposal.DiscountedMonthlyFee,
            DiscountMonths = proposal.DiscountMonths,
            OneTimeFee = proposal.OneTimeFee ?? same?.OneTimeFee,
            SourceUrl = proposal.SourceUrl,
            CheckedAt = LocalCalendar.Today(clock),
            Notes = Truncate($"Automatiškai iš šaltinio „{proposal.PriceSource?.Name}“. {proposal.Explanation}".Trim(), 1000),
        };
        db.PlanPriceVersions.Add(version);
        proposal.Status = PriceProposalStatus.Applied;
        proposal.DecidedAt = clock.GetUtcNow();
        proposal.DecidedByUserId = userId;
        proposal.PlanPriceVersionId = version.Id;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Kainų pasiūlymas {ProposalId} pritaikytas planui {PlanId} nuo {ValidFrom}", proposal.Id, proposal.ServicePlanId, from);
        return ServiceResult<PriceProposalResponse>.Ok(ToResponse(proposal));
    }

    public async Task<ServiceResult<PriceProposalResponse>> RejectProposalAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var proposal = await db.Set<PriceChangeProposal>().Include(p => p.PriceSource).Include(p => p.ServicePlan!).ThenInclude(p => p.Provider)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (proposal is null) return ServiceResult<PriceProposalResponse>.Fail(ServiceError.NotFound, "Pasiūlymas nerastas.");
        if (proposal.Status != PriceProposalStatus.Pending)
            return ServiceResult<PriceProposalResponse>.Fail(ServiceError.Conflict, "Pasiūlymas jau išspręstas.");
        proposal.Status = PriceProposalStatus.Rejected;
        proposal.DecidedAt = clock.GetUtcNow();
        proposal.DecidedByUserId = userId;
        await db.SaveChangesAsync(ct);
        return ServiceResult<PriceProposalResponse>.Ok(ToResponse(proposal));
    }

    public async Task<IReadOnlyList<MarketPriceResponse>> ListMarketPricesAsync(CancellationToken ct = default) =>
        (await db.Set<MarketPriceMonth>().AsNoTracking().OrderByDescending(m => m.Month).Take(24).ToListAsync(ct))
            .Select(m => new MarketPriceResponse(m.Area, m.Month, m.AveragePriceEurMwh, m.PointCount, m.IsComplete, m.UpdatedAt)).ToList();

    private static PriceImportRunResponse ToResponse(PriceImportRun r) => new(
        r.Id, r.PriceSourceId, r.StartedAt, r.FinishedAt, r.Status, r.ItemCount, r.ProposalCount,
        r.WarningsJson is null ? [] : JsonSerializer.Deserialize<List<string>>(r.WarningsJson, Json) ?? [], r.Error);

    private static PriceProposalResponse ToResponse(PriceChangeProposal p) => new(
        p.Id, p.PriceSourceId, p.PriceSource?.Name ?? "", p.ServicePlanId, p.ServicePlan?.Name ?? "", p.ServicePlan?.Provider?.Name ?? "",
        p.ServicePlan?.Category ?? ContractCategory.Electricity, p.ValidFrom, p.ValidTo, p.MonthlyFee, p.EnergyPricePerKwh,
        p.DiscountedMonthlyFee, p.DiscountMonths, p.OneTimeFee, p.CurrentMonthlyFee, p.CurrentEnergyPricePerKwh, p.Explanation,
        p.SourceUrl, p.Status, p.CreatedAt, p.DecidedAt);

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
}

/// <summary>Kas valandą paleidžia šaltinius, kurių laikas (pagal <see cref="PriceSource.IntervalHours"/>).</summary>
public class PriceImportWorker(IServiceScopeFactory scopes, IOptions<PriceSourceSettings> options, TimeProvider clock, ILogger<PriceImportWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.WorkerEnabled) return;
        try { await Task.Delay(TimeSpan.FromMinutes(3), clock, stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1), clock);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var count = await scope.ServiceProvider.GetRequiredService<IPriceImportService>().RunDueAsync(stoppingToken);
                if (count > 0) logger.LogInformation("Nuskaityta kainų šaltinių: {Count}", count);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Kainų šaltinių nuskaitymas nepavyko");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }
}
