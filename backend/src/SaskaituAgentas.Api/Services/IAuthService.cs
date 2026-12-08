using SaskaituAgentas.Api.Dtos;

namespace SaskaituAgentas.Api.Services;

public interface IAuthService
{
    /// <summary>Sukuria vartotoją ir jo namų ūkį (vartotojas tampa savininku) ir iškart prijungia.</summary>
    Task<ServiceResult<AuthSession>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<ServiceResult<AuthSession>> LoginAsync(LoginRequest request, CancellationToken ct = default);

    /// <summary>Pakeičia galiojantį atnaujinimo žetoną nauju (rotacija).</summary>
    Task<ServiceResult<AuthSession>> RefreshAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Atšaukia atnaujinimo žetoną. Idempotentiška – nežinomas žetonas nėra klaida.</summary>
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Išsiunčia atkūrimo nuorodą, jei vartotojas egzistuoja. Rezultatas neatskleidžia, ar egzistuoja.</summary>
    Task ForgotPasswordAsync(string email, CancellationToken ct = default);
    Task<ServiceResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);

    Task<UserResponse?> GetUserAsync(Guid userId, CancellationToken ct = default);

    /// <summary>Pakeičia vardą ir el. paštą. Užimtas el. paštas → <see cref="ServiceError.Conflict"/>.</summary>
    Task<ServiceResult<UserResponse>> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);

    /// <summary>Pakeičia slaptažodį, atjungia kitas sesijas ir išduoda naują sesiją šiam įrenginiui.</summary>
    Task<ServiceResult<AuthSession>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);
}
