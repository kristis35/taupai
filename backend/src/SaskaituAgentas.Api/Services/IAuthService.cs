using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

public interface IAuthService
{
    /// <summary>Sukuria vartotoją ir jo namų ūkį (vartotojas tampa savininku) ir iškart prijungia.</summary>
    Task<ServiceResult<AuthSession>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    /// <summary>Slaptažodžio patikra. Jei paskyroje įjungtas MFA – sesija neišduodama, grąžinamas <c>MfaUserId</c>.</summary>
    Task<ServiceResult<LoginOutcome>> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Antrasis prisijungimo žingsnis: TOTP arba atsarginis kodas.</summary>
    Task<ServiceResult<AuthSession>> VerifyMfaLoginAsync(Guid userId, string code, CancellationToken ct = default);

    Task<ServiceResult<MfaStatusResponse>> GetMfaStatusAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<MfaSetupResponse>> BeginMfaSetupAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<MfaEnableResult>> EnableMfaAsync(Guid userId, string code, CancellationToken ct = default);
    Task<ServiceResult<AuthSession>> DisableMfaAsync(Guid userId, MfaDisableRequest request, CancellationToken ct = default);
    Task<ServiceResult<MfaRecoveryCodesResponse>> RegenerateRecoveryCodesAsync(Guid userId, string code, CancellationToken ct = default);

    /// <summary>Pakeičia galiojantį atnaujinimo žetoną nauju (rotacija).</summary>
    Task<ServiceResult<AuthSession>> RefreshAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Atšaukia atnaujinimo žetoną. Idempotentiška – nežinomas žetonas nėra klaida.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Išsiunčia atkūrimo nuorodą, jei vartotojas egzistuoja. Rezultatas neatskleidžia, ar egzistuoja.</summary>
    Task ForgotPasswordAsync(string email, CancellationToken ct = default);
    Task<ServiceResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);

    Task<UserResponse?> GetUserAsync(Guid userId, bool mfaAuthenticated, CancellationToken ct = default);

    /// <summary>Pakeičia vardą ir el. paštą. Užimtas el. paštas → <see cref="ServiceError.Conflict"/>.</summary>
    Task<ServiceResult<UserResponse>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>Pakeičia slaptažodį, atjungia kitas sesijas ir išduoda naują sesiją šiam įrenginiui.</summary>
    Task<ServiceResult<AuthSession>> ChangePasswordAsync(Guid userId, bool mfaAuthenticated, ChangePasswordRequest request, CancellationToken ct = default);
}
