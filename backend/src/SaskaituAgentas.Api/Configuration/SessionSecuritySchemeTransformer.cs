using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using SaskaituAgentas.Api.Auth;

namespace SaskaituAgentas.Api.Configuration;

/// <summary>
/// Aprašo autentifikaciją OpenAPI dokumente: pagrindinis būdas – HttpOnly sesijos slapukas (Swagger UI jį naudoja
/// automatiškai po <c>POST /api/auth/login</c>, nes yra toje pačioje kilmėje kaip API).
/// </summary>
public sealed class SessionSecuritySchemeTransformer(IOptions<SessionCookieSettings> cookies) : IOpenApiDocumentTransformer
{
    private const string CookieSchemeId = "SessionCookie";

    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes[CookieSchemeId] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = cookies.Value.AccessCookieName,
            Description = "HttpOnly slapukas, nustatomas POST /api/auth/login arba /api/auth/register. Nieko įvesti nereikia.",
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(CookieSchemeId, document)] = [] });
        return Task.CompletedTask;
    }
}
