using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Auth;

public static class AppClaims
{
    public const string HouseholdId = "household_id";

    /// <summary>Sistemos vaidmuo (<see cref="UserRole"/>). Naudojamas kaip <c>RoleClaimType</c>, todėl veikia <c>[Authorize(Roles = ...)]</c>.</summary>
    public const string Role = "role";

    /// <summary>Vaidmuo namų ūkyje (<see cref="Models.HouseholdRole"/>).</summary>
    public const string HouseholdRole = "household_role";

    /// <summary>Autentifikacijos metodai (RFC 8176). <see cref="MfaMethod"/> – sesija patvirtinta antruoju veiksniu.</summary>
    public const string AuthMethods = "amr";

    public const string MfaMethod = "mfa";
}

/// <summary>Autorizacijos politikų pavadinimai.</summary>
public static class Policies
{
    /// <summary>Tik <see cref="UserRole.Admin"/>.</summary>
    public const string Admin = "Admin";

    /// <summary>Klientų maršrutai. Administratorius irgi turi savo namų ūkį, todėl leidžiami abu vaidmenys.</summary>
    public const string Customer = "Customer";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)
            ?? throw new InvalidOperationException("Žetone nėra 'sub' teiginio."));

    public static Guid GetHouseholdId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(AppClaims.HouseholdId)
            ?? throw new InvalidOperationException("Žetone nėra 'household_id' teiginio."));

    public static bool IsHouseholdOwner(this ClaimsPrincipal user) =>
        user.FindFirstValue(AppClaims.HouseholdRole) == nameof(HouseholdRole.Owner);

    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(nameof(UserRole.Admin));

    public static bool IsMfaAuthenticated(this ClaimsPrincipal user) =>
        user.HasClaim(AppClaims.AuthMethods, AppClaims.MfaMethod);
}
