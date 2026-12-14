using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Prometheus;

namespace SaskaituAgentas.Api.Configuration;

/// <summary>Atvirkštinis tarpinis serveris (Caddy / nginx), kuris baigia HTTPS ir perduoda kliento IP.</summary>
public class ReverseProxySettings
{
    public const string Section = "ReverseProxy";

    /// <summary>Priimti <c>X-Forwarded-For</c> / <c>X-Forwarded-Proto</c> antraštes.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Tinklai (CIDR, per kablelį), iš kurių priimamos persiuntimo antraštės, pvz. Docker tinklas <c>172.16.0.0/12</c>.
    /// Kitų šaltinių antraštės ignoruojamos – kitaip klientas galėtų apsimesti kitu IP ir apeiti užklausų ribojimą.
    /// </summary>
    public string KnownNetworks { get; set; } = "10.0.0.0/8,172.16.0.0/12,192.168.0.0/16,127.0.0.1/32";
}

public class MetricsSettings
{
    public const string Section = "Metrics";

    /// <summary>Prometheus metrikos <c>/metrics</c>. Atvirkštinis serveris šio kelio į internetą neturi leisti.</summary>
    public bool Enabled { get; set; }
}

public static class Observability
{
    public static void AddAppObservability(this WebApplicationBuilder builder)
    {
        // Produkcijoje – JSON žurnalai (vienas įrašas eilutėje), patogu rinkti Loki / CloudWatch / ELK ir pan.
        if (builder.Configuration["Logging:Format"] is "json")
        {
            builder.Logging.ClearProviders();
            builder.Logging.AddJsonConsole(o =>
            {
                o.IncludeScopes = true;
                o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
                o.UseUtcTimestamp = true;
            });
        }

        var proxy = builder.Configuration.GetSection(ReverseProxySettings.Section).Get<ReverseProxySettings>() ?? new();
        if (proxy.Enabled)
        {
            builder.Services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
                o.ForwardLimit = 1;
                o.KnownProxies.Clear();
                o.KnownIPNetworks.Clear();
                foreach (var cidr in proxy.KnownNetworks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
            });
        }
    }

    /// <summary>Persiuntimo antraštės – pačioje pradžioje, kad IP ir schema būtų teisingi visur toliau.</summary>
    public static void UseAppForwardedHeaders(this WebApplication app)
    {
        var proxy = app.Configuration.GetSection(ReverseProxySettings.Section).Get<ReverseProxySettings>() ?? new();
        if (proxy.Enabled) app.UseForwardedHeaders();
    }

    /// <summary>Saugumo antraštės API atsakymams (HSTS nustato atvirkštinis serveris).</summary>
    public static void UseSecurityHeaders(this WebApplication app) => app.Use(async (context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Cross-Origin-Resource-Policy"] = "same-site";
        if (!context.Request.Path.StartsWithSegments("/swagger"))
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        await next();
    });

    /// <summary>
    /// Vienas žurnalo įrašas kiekvienai užklausai: metodas, kelias (be užklausos eilutės – joje gali būti asmens
    /// duomenų), būsena, trukmė, vartotojas, trace ID. Sveikatos patikros ir metrikos nežurnaluojamos.
    /// </summary>
    public static void UseRequestLogging(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Http");
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path;
            if (path.StartsWithSegments("/health") || path.StartsWithSegments("/metrics"))
            {
                await next();
                return;
            }

            var started = Stopwatch.GetTimestamp();
            try
            {
                await next();
            }
            finally
            {
                var status = context.Response.StatusCode;
                var level = status >= 500 ? LogLevel.Error : status is 401 or 403 or 429 ? LogLevel.Warning : LogLevel.Information;
                logger.Log(level, "HTTP {Method} {Path} → {StatusCode} per {ElapsedMs:0} ms, vartotojas {UserId}, IP {ClientIp}, trace {TraceId}",
                    context.Request.Method, path.Value, status, Stopwatch.GetElapsedTime(started).TotalMilliseconds,
                    context.User.FindFirst("sub")?.Value ?? "-", context.Connection.RemoteIpAddress?.ToString() ?? "-",
                    Activity.Current?.TraceId.ToString() ?? context.TraceIdentifier);
            }
        });
    }

    public static void UseAppMetrics(this WebApplication app)
    {
        var settings = app.Configuration.GetSection(MetricsSettings.Section).Get<MetricsSettings>() ?? new();
        if (!settings.Enabled) return;
        app.UseHttpMetrics();
    }

    public static void MapAppMetrics(this WebApplication app)
    {
        var settings = app.Configuration.GetSection(MetricsSettings.Section).Get<MetricsSettings>() ?? new();
        if (settings.Enabled) app.MapMetrics("/metrics");
    }
}
