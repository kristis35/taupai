using System.ComponentModel.DataAnnotations;

namespace SaskaituAgentas.Api.Auth;

public class JwtSettings
{
    public const string Section = "Jwt";

    [Required] public string Issuer { get; set; } = "saskaitu-agentas";
    [Required] public string Audience { get; set; } = "saskaitu-agentas";

    /// <summary>HMAC-SHA256 raktas. Bent 32 simboliai; produkcijoje – tik per aplinkos kintamąjį <c>Jwt__SigningKey</c>.</summary>
    [Required, MinLength(32, ErrorMessage = "Jwt:SigningKey turi būti bent 32 simbolių.")]
    public string SigningKey { get; set; } = "";

    [Range(1, 1440)] public int AccessTokenMinutes { get; set; } = 15;
    [Range(1, 365)] public int RefreshTokenDays { get; set; } = 30;
}

public class AdminSettings
{
    public const string Section = "Admin";

    /// <summary>
    /// El. paštai (atskirti kableliais), kurie registruojantis ar prisijungiant gauna <c>Admin</c> vaidmenį.
    /// Taip sukuriamas pirmasis administratorius; kitus galima paskirti per <c>/api/admin/users/{id}/role</c>.
    /// </summary>
    public string Emails { get; set; } = "";

    public bool IsAdminEmail(string normalizedEmail) =>
        Emails.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(e => string.Equals(e, normalizedEmail, StringComparison.OrdinalIgnoreCase));
}

public class PasswordResetSettings
{
    public const string Section = "PasswordReset";

    /// <summary>Frontend puslapis, į kurį veda laiške esanti nuoroda; prie jo pridedamas <c>?token=...</c>.</summary>
    [Required, Url] public string ResetUrl { get; set; } = "http://localhost:3000/reset-password";

    [Range(5, 1440)] public int TokenMinutes { get; set; } = 60;
}

/// <summary>Sesijos slapukų (HttpOnly) nustatymai. Žetonai naršyklės JavaScript'ui nepasiekiami.</summary>
public class SessionCookieSettings
{
    public const string Section = "SessionCookies";

    /// <summary>Prieigos JWT slapukas; siunčiamas su visomis API užklausomis (<c>Path=/</c>).</summary>
    [Required, RegularExpression("^[A-Za-z0-9_-]+$")] public string AccessCookieName { get; set; } = "sa_access";

    /// <summary>Atnaujinimo žetono slapukas; siunčiamas tik į <see cref="RefreshCookiePath"/>.</summary>
    [Required, RegularExpression("^[A-Za-z0-9_-]+$")] public string RefreshCookieName { get; set; } = "sa_refresh";

    [Required] public string RefreshCookiePath { get; set; } = "/api/auth";

    /// <summary>Slapuko domenas (pvz. <c>.saskaituagentas.lt</c>). Tuščias – tik API serveris (rekomenduojama).</summary>
    public string? Domain { get; set; }

    /// <summary>Secure atributas. Produkcijoje visada <c>true</c>; per HTTP vietoje galima išjungti.</summary>
    public bool Secure { get; set; } = true;

    /// <summary>Lax – slapukai nesiunčiami su kitų svetainių POST užklausomis (CSRF apsauga).</summary>
    public SameSiteMode SameSite { get; set; } = SameSiteMode.Lax;

    /// <summary>
    /// Laikas, per kurį jau rotuotas atnaujinimo žetonas, pateiktas dar kartą, laikomas lygiagrečia užklausa
    /// (pvz. kelios kortelės), o ne vagyste – sesijos neatšaukiamos.
    /// </summary>
    [Range(0, 300)] public int RefreshReuseGraceSeconds { get; set; } = 30;
}

/// <summary>Dviejų veiksnių autentifikacija (TOTP).</summary>
public class MfaSettings
{
    public const string Section = "Mfa";

    /// <summary>Administratoriaus maršrutai (<c>/api/admin/*</c>) leidžiami tik sesijai, patvirtintai antruoju veiksniu.</summary>
    public bool RequiredForAdmins { get; set; } = true;

    /// <summary>Pavadinimas autentifikavimo programėlėje.</summary>
    [Required] public string Issuer { get; set; } = "SąskaitųAgentas.lt";

    /// <summary>Kiek laiko po slaptažodžio galima įvesti MFA kodą.</summary>
    [Range(1, 30)] public int ChallengeMinutes { get; set; } = 5;

    [Required, RegularExpression("^[A-Za-z0-9_-]+$")] public string ChallengeCookieName { get; set; } = "sa_mfa";

    [Range(5, 20)] public int RecoveryCodeCount { get; set; } = 10;
}

/// <summary>Laikinas paskyros užrakinimas po nesėkmingų prisijungimo bandymų (papildo IP užklausų ribojimą).</summary>
public class LockoutSettings
{
    public const string Section = "Lockout";

    [Range(3, 100)] public int MaxFailedAttempts { get; set; } = 10;
    [Range(1, 1440)] public int LockoutMinutes { get; set; } = 15;
}
