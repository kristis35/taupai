using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required, StringLength(200, MinimumLength = 1)] string FullName,
    /// <summary>Namų ūkio pavadinimas; jei nenurodytas – „{Vardas} namų ūkis“.</summary>
    [StringLength(200)] string? HouseholdName);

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
    DateTimeOffset CreatedAt)
{
    public static UserResponse From(User u) =>
        new(u.Id, u.Email, u.FullName, u.Role, u.HouseholdId, u.HouseholdRole, u.CreatedAt);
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
