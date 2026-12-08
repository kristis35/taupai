using SaskaituAgentas.Api.Configuration;

namespace SaskaituAgentas.Api.Auth;

/// <summary>
/// CSRF apsauga slapukais autentifikuotoms užklausoms. Keičiančios užklausos (POST, PUT, PATCH, DELETE) su
/// <c>Origin</c> antrašte priimamos tik iš leidžiamų frontend kilmių arba iš paties API (Swagger UI).
/// Papildo <c>SameSite=Lax</c>, kuris neapsaugo nuo kitų to paties domeno subdomenų.
/// </summary>
public class OriginCheckMiddleware(RequestDelegate next, CorsSettings cors, ILogger<OriginCheckMiddleware> logger)
{
    private readonly HashSet<string> allowed = new(cors.GetOrigins(), StringComparer.OrdinalIgnoreCase);

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method))
            return next(context);

        // Ne naršyklės klientai (curl, testai) Origin nesiunčia; naršyklės jį siunčia su visomis keičiančiomis užklausomis.
        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin) || allowed.Contains(origin) || IsSameOrigin(request, origin))
            return next(context);

        logger.LogWarning("Atmesta {Method} {Path} užklausa iš neleidžiamos kilmės {Origin}", request.Method, request.Path, origin);
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    private static bool IsSameOrigin(HttpRequest request, string origin) =>
        string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase);
}
