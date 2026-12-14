using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required, StringLength(200, MinimumLength = 1)] string FullName,
    /// <summary>Namų ūkio pavadinimas; jei nenurodytas – „{Vardas} namų ūkis“.</summary>
    [StringLength(200)] string? HouseholdName,
    /// <summary>Sutinku su paslaugų sąlygomis ir susipažinau su privatumo politika (privaloma).</summary>
    bool AcceptTerms = false,
    /// <summary>Kvietimo į esamą namų ūkį žetonas (NEXT-02): tada naujas namų ūkis nekuriamas.</summary>
    [StringLength(200)] string? InvitationToken = null);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record ForgotPasswordRequest([Required, EmailAddress] string Email);

public record ResetPasswordRequest(
    [Required] string Token,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public record UpdateProfileRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(200, MinimumLength = 1)] string FullName);

public record ChangePasswordRequest(
    [Required] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 8)] string NewPassword);

public record UserResponse(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid HouseholdId,
    HouseholdRole HouseholdRole,
    DateTimeOffset CreatedAt,
    /// <summary>Paskyroje įjungtas antrasis veiksnys (TOTP).</summary>
    bool MfaEnabled,
    /// <summary>Ši sesija patvirtinta antruoju veiksniu.</summary>
    bool MfaAuthenticated = false,
    /// <summary>Administratorius, kurio sesija dar nepatvirtinta MFA – administravimo maršrutai neleidžiami.</summary>
    bool MfaRequired = false)
{
    /// <summary>Vartotojas sutiko su dabartine sąlygų ir privatumo politikos versija.</summary>
    public string? TermsVersion { get; init; }
    public bool TermsAccepted => TermsVersion == Legal.LegalDocuments.Version;

    public static UserResponse From(User u) =>
        new(u.Id, u.Email, u.FullName, u.Role, u.HouseholdId, u.HouseholdRole, u.CreatedAt, u.MfaEnabled) { TermsVersion = u.TermsVersion };

    public UserResponse ForSession(bool mfaAuthenticated, bool adminMfaRequired) => this with
    {
        MfaAuthenticated = mfaAuthenticated,
        MfaRequired = adminMfaRequired && Role == UserRole.Admin && !mfaAuthenticated,
    };
}

/// <summary>Išduota sesija (vidinis modelis). Žetonai keliauja tik HttpOnly slapukais, ne atsakymo turiniu.</summary>
public record AuthSession(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserResponse User);

/// <summary>Atsakymas po prisijungimo / registracijos / atnaujinimo. Žetonų jame nėra – jie nustatomi slapukais.</summary>
public record SessionResponse(UserResponse User, DateTimeOffset AccessTokenExpiresAt, DateTimeOffset RefreshTokenExpiresAt)
{
    public static SessionResponse From(AuthSession s) => new(s.User, s.AccessTokenExpiresAt, s.RefreshTokenExpiresAt);
}

/// <summary>Prisijungimo rezultatas: arba sesija, arba reikalaujamas MFA kodas (tada sesija dar neišduota).</summary>
public record LoginOutcome(AuthSession? Session, Guid? MfaUserId);

/// <summary>Atsakymas, kai po slaptažodžio reikia MFA kodo (HTTP 202). Iššūkis laikomas HttpOnly slapuke.</summary>
public record MfaChallengeResponse(bool MfaRequired, DateTimeOffset ExpiresAt);

/// <summary>MFA kodas: 6 skaitmenų TOTP arba atsarginis kodas.</summary>
public record MfaCodeRequest([Required, StringLength(32, MinimumLength = 6)] string Code);

public record MfaDisableRequest([Required] string Password, [Required, StringLength(32, MinimumLength = 6)] string Code);

public record MfaStatusResponse(bool Enabled, DateTimeOffset? EnabledAt, int RecoveryCodesLeft, bool RequiredForRole);

/// <summary>Nustatymo pradžia: paslaptis rankiniam įvedimui ir otpauth:// nuoroda QR kodui.</summary>
public record MfaSetupResponse(string Secret, string OtpauthUri);

/// <summary>Įjungus MFA ar pergeneravus: atsarginiai kodai rodomi tik vieną kartą.</summary>
public record MfaRecoveryCodesResponse(IReadOnlyList<string> RecoveryCodes, SessionResponse? Session);

/// <summary>Įjungus MFA: atsarginiai kodai ir nauja (MFA patvirtinta) sesija. Vidinis modelis.</summary>
public record MfaEnableResult(IReadOnlyList<string> RecoveryCodes, AuthSession Session);

/// <summary>Paskyros ištrynimas – reikia slaptažodžio.</summary>
public record DeleteAccountRequest([Required] string Password);
