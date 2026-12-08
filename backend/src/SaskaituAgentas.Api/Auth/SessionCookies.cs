using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Auth;

/// <summary>Rašo, skaito ir trina sesijos slapukus.</summary>
public interface ISessionCookies
{
    void Write(HttpResponse response, AuthSession session);
    void Clear(HttpResponse response);
    string? ReadAccessToken(HttpRequest request);
    string? ReadRefreshToken(HttpRequest request);
}

public class SessionCookies(IOptions<SessionCookieSettings> options) : ISessionCookies
{
    private readonly SessionCookieSettings settings = options.Value;

    public void Write(HttpResponse response, AuthSession session)
    {
        response.Cookies.Append(settings.AccessCookieName, session.AccessToken, Options("/", session.AccessTokenExpiresAt));
        response.Cookies.Append(settings.RefreshCookieName, session.RefreshToken,
            Options(settings.RefreshCookiePath, session.RefreshTokenExpiresAt));
        NoStore(response);
    }

    public void Clear(HttpResponse response)
    {
        response.Cookies.Delete(settings.AccessCookieName, Options("/", null));
        response.Cookies.Delete(settings.RefreshCookieName, Options(settings.RefreshCookiePath, null));
        NoStore(response);
    }

    public string? ReadAccessToken(HttpRequest request) => NullIfEmpty(request.Cookies[settings.AccessCookieName]);

    public string? ReadRefreshToken(HttpRequest request) => NullIfEmpty(request.Cookies[settings.RefreshCookieName]);

    private CookieOptions Options(string path, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = settings.Secure,
        SameSite = settings.SameSite,
        Domain = string.IsNullOrWhiteSpace(settings.Domain) ? null : settings.Domain,
        Path = path,
        Expires = expires,
        IsEssential = true, // būtini prisijungimui – ne sekimo slapukai
    };

    // Atsakymai su Set-Cookie neturi būti talpinami tarpiniuose serveriuose.
    private static void NoStore(HttpResponse response) => response.Headers.CacheControl = "no-store";

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
