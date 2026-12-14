using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SaskaituAgentas.Api.Auth;

namespace SaskaituAgentas.Api.Configuration;

/// <summary>Užklausų ribojimo politikų pavadinimai (<c>[EnableRateLimiting(...)]</c>).</summary>
public static class RateLimitPolicies
{
    /// <summary>Visi <c>/api/auth/*</c> maršrutai – pagal IP.</summary>
    public const string Auth = "auth";

    /// <summary>Prisijungimas, MFA kodai, slaptažodžio atkūrimas – griežčiau, pagal IP (slaptažodžių / kodų spėliojimas).</summary>
    public const string AuthStrict = "auth-strict";

    /// <summary>Dokumentų įkėlimas – pagal vartotoją (disko vieta, antivirusinis skenavimas).</summary>
    public const string Uploads = "uploads";

    /// <summary>Brangūs veiksmai: AI ištraukimas, pasiūlymų skaičiavimas, „Sutvarkyk už mane“ užklausos – pagal vartotoją.</summary>
    public const string Expensive = "expensive";
}

public class RateLimitSettings
{
    public const string Section = "RateLimiting";

    [Range(1, 10_000)] public int AuthPermitsPerMinute { get; set; } = 20;
    [Range(1, 10_000)] public int AuthStrictPermitsPerMinute { get; set; } = 10;
    [Range(1, 10_000)] public int UploadsPer10Minutes { get; set; } = 30;
    [Range(1, 10_000)] public int ExpensivePer10Minutes { get; set; } = 30;

    /// <summary>Bendras visų API užklausų limitas vienam vartotojui (arba IP, jei neprisijungęs).</summary>
    [Range(1, 1_000_000)] public int GlobalPermitsPerMinute { get; set; } = 300;
}

public static class RateLimiting
{
    public static IServiceCollection AddAppRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection(RateLimitSettings.Section).Get<RateLimitSettings>() ?? new RateLimitSettings();
        Validator.ValidateObject(settings, new ValidationContext(settings), validateAllProperties: true);

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                var response = context.HttpContext.Response;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RateLimiting");
                logger.LogWarning("Viršytas užklausų limitas: {Method} {Path}, {Partition}",
                    context.HttpContext.Request.Method, context.HttpContext.Request.Path, PartitionKey(context.HttpContext));
                await Results.Problem(
                        "Per daug užklausų. Palaukite kelias minutes ir bandykite dar kartą.",
                        statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(context.HttpContext);
            };

            // Bendras limitas: pagal vartotoją (prisijungus) arba IP; sveikatos patikros ir metrikos neribojamos.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
                IsInfrastructure(http.Request.Path)
                    ? RateLimitPartition.GetNoLimiter("infrastructure")
                    : RateLimitPartition.GetFixedWindowLimiter("global:" + PartitionKey(http), _ => Window(settings.GlobalPermitsPerMinute, 1)));

            options.AddPolicy(RateLimitPolicies.Auth, http =>
                RateLimitPartition.GetFixedWindowLimiter("ip:" + ClientIp(http), _ => Window(settings.AuthPermitsPerMinute, 1)));
            options.AddPolicy(RateLimitPolicies.AuthStrict, http =>
                RateLimitPartition.GetFixedWindowLimiter("ip:" + ClientIp(http), _ => Window(settings.AuthStrictPermitsPerMinute, 1)));
            options.AddPolicy(RateLimitPolicies.Uploads, http =>
                RateLimitPartition.GetSlidingWindowLimiter(PartitionKey(http), _ => Sliding(settings.UploadsPer10Minutes, 10)));
            options.AddPolicy(RateLimitPolicies.Expensive, http =>
                RateLimitPartition.GetSlidingWindowLimiter(PartitionKey(http), _ => Sliding(settings.ExpensivePer10Minutes, 10)));
        });
    }

    private static FixedWindowRateLimiterOptions Window(int permits, int minutes) =>
        new() { PermitLimit = permits, Window = TimeSpan.FromMinutes(minutes), QueueLimit = 0 };

    private static SlidingWindowRateLimiterOptions Sliding(int permits, int minutes) =>
        new() { PermitLimit = permits, Window = TimeSpan.FromMinutes(minutes), SegmentsPerWindow = minutes, QueueLimit = 0 };

    /// <summary>Prisijungęs – vartotojo ID (keli namų ūkiai už vieno NAT nesidalija limitu); kitaip – IP.</summary>
    private static string PartitionKey(HttpContext http) =>
        http.User.Identity?.IsAuthenticated == true && http.User.FindFirst("sub")?.Value is { } sub
            ? "user:" + sub
            : "ip:" + ClientIp(http);

    /// <summary>Kliento IP. Už atvirkštinio tarpinio serverio – iš <c>X-Forwarded-For</c> (žr. <c>ReverseProxy</c> nustatymus).</summary>
    private static string ClientIp(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static bool IsInfrastructure(PathString path) =>
        path.StartsWithSegments("/health") || path.StartsWithSegments("/metrics");
}
