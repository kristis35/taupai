using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// Autentifikacija. Sesija laikoma HttpOnly slapukuose: trumpalaikis prieigos JWT ir ilgalaikis atnaujinimo žetonas
/// (pastarasis siunčiamas tik į <c>/api/auth</c>). Atsakymų turinyje žetonų nėra.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
[EnableRateLimiting(AuthController.RateLimitPolicy)]
public class AuthController(IAuthService service, ISessionCookies cookies) : ControllerBase
{
    public const string RateLimitPolicy = "auth";

    /// <summary>Registracija: sukuria vartotoją, jo namų ūkį ir pradeda sesiją.</summary>
    [HttpPost("register")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SessionResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var result = await service.RegisterAsync(request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!);
        return CreatedAtAction(nameof(Me), null, SessionResponse.From(result.Value!));
    }

    [HttpPost("login")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await service.LoginAsync(request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }

    /// <summary>Pratęsia sesiją pagal atnaujinimo slapuką. Senasis atnaujinimo žetonas atšaukiamas (rotacija).</summary>
    [HttpPost("refresh")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> Refresh(CancellationToken ct)
    {
        var refreshToken = cookies.ReadRefreshToken(Request);
        if (refreshToken is null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Sesija nebegalioja. Prisijunkite iš naujo.");

        var result = await service.RefreshAsync(refreshToken, ct);
        if (!result.IsSuccess)
        {
            // Slapukų netriname: jei tai lygiagreti užklausa, kita jau nustatė naujus.
            return this.ToProblem(result);
        }

        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }

    /// <summary>Atsijungimas: atšaukia atnaujinimo žetoną ir ištrina sesijos slapukus.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (cookies.ReadRefreshToken(Request) is { } refreshToken)
            await service.LogoutAsync(refreshToken, ct);

        cookies.Clear(Response);
        return NoContent();
    }

    /// <summary>Išsiunčia slaptažodžio atkūrimo nuorodą. Visada 202 – neatskleidžiama, ar paskyra egzistuoja.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await service.ForgotPasswordAsync(request.Email, ct);
        return Accepted();
    }

    /// <summary>Nustato naują slaptažodį pagal atkūrimo žetoną ir atjungia visas sesijas.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var result = await service.ResetPasswordAsync(request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Clear(Response); // šios naršyklės sesija (jei buvo) taip pat baigiama
        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken ct) =>
        await service.GetUserAsync(User.GetUserId(), ct) is { } u ? Ok(u) : Unauthorized();

    /// <summary>Profilio atnaujinimas (vardas, el. paštas).</summary>
    [HttpPut("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
    {
        var result = await service.UpdateProfileAsync(User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Slaptažodžio keitimas. Kitos sesijos atjungiamos, šiai nustatomi nauji sesijos slapukai.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await service.ChangePasswordAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }
}
