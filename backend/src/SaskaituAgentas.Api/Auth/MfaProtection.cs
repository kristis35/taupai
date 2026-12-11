using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace SaskaituAgentas.Api.Auth;

/// <summary>
/// MFA paslapčių šifravimas DB ir trumpalaikis prisijungimo iššūkis (po slaptažodžio, prieš MFA kodą), laikomas
/// HttpOnly slapuke. Abu – per ASP.NET Data Protection (raktai: <c>DataProtection:KeysPath</c>).
/// </summary>
public class MfaProtection(IDataProtectionProvider provider, IOptions<MfaSettings> options, TimeProvider clock)
{
    private readonly IDataProtector secrets = provider.CreateProtector("SaskaituAgentas.Mfa.Secret.v1");
    private readonly ITimeLimitedDataProtector challenges =
        provider.CreateProtector("SaskaituAgentas.Mfa.Challenge.v1").ToTimeLimitedDataProtector();

    public string ProtectSecret(byte[] secret) => secrets.Protect(Convert.ToBase64String(secret));

    public byte[] UnprotectSecret(string protectedSecret) => Convert.FromBase64String(secrets.Unprotect(protectedSecret));

    public (string Value, DateTimeOffset ExpiresAt) CreateChallenge(Guid userId)
    {
        var expires = clock.GetUtcNow().AddMinutes(options.Value.ChallengeMinutes);
        return (challenges.Protect(userId.ToString("N", CultureInfo.InvariantCulture), expires), expires);
    }

    /// <summary>Iššūkio vartotojas arba null (suklastotas / pasibaigęs).</summary>
    public Guid? ReadChallenge(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        try
        {
            return Guid.TryParseExact(challenges.Unprotect(value, out _), "N", out var id) ? id : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void WriteChallengeCookie(HttpResponse response, string value, DateTimeOffset expires, SessionCookieSettings cookies) =>
        response.Cookies.Append(options.Value.ChallengeCookieName, value, ChallengeCookieOptions(cookies, expires));

    public string? ReadChallengeCookie(HttpRequest request) => request.Cookies[options.Value.ChallengeCookieName];

    public void ClearChallengeCookie(HttpResponse response, SessionCookieSettings cookies) =>
        response.Cookies.Delete(options.Value.ChallengeCookieName, ChallengeCookieOptions(cookies, null));

    private static CookieOptions ChallengeCookieOptions(SessionCookieSettings cookies, DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = cookies.Secure,
        SameSite = SameSiteMode.Strict,
        Domain = string.IsNullOrWhiteSpace(cookies.Domain) ? null : cookies.Domain,
        Path = "/api/auth/mfa",
        Expires = expires,
        IsEssential = true,
    };

    // --- Atsarginiai kodai: 10 simbolių (xxxxx-xxxxx), DB saugoma tik SHA-256 maiša ---

    private const string RecoveryAlphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    public static string NewRecoveryCode()
    {
        var chars = new char[10];
        for (var i = 0; i < chars.Length; i++) chars[i] = RecoveryAlphabet[RandomNumberGenerator.GetInt32(RecoveryAlphabet.Length)];
        return $"{new string(chars, 0, 5)}-{new string(chars, 5, 5)}";
    }

    public static string HashRecoveryCode(string code) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeRecoveryCode(code))));

    public static string NormalizeRecoveryCode(string code) =>
        new(code.Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    public static bool LooksLikeRecoveryCode(string code) => NormalizeRecoveryCode(code).Length == 10;
}
