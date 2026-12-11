using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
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
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController(
    IAuthService service,
    ISessionCookies cookies,
    MfaProtection mfa,
    IOptions<SessionCookieSettings> cookieOptions,
    IOptions<MfaSettings> mfaOptions) : ControllerBase
{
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

    /// <summary>
    /// Prisijungimas. Jei paskyroje įjungtas MFA – 202 su <c>mfaRequired</c>: sesija dar neišduota, MFA kodą reikia
    /// pateikti per <c>POST /api/auth/mfa/verify</c> (iššūkis laikomas HttpOnly slapuke kelias minutes).
    /// </summary>
    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<MfaChallengeResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<SessionResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await service.LoginAsync(request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        if (result.Value!.MfaUserId is { } userId)
        {
            cookies.Clear(Response); // ankstesnė (pvz. kito vartotojo) sesija šioje naršyklėje baigiama
            var (challenge, expires) = mfa.CreateChallenge(userId);
            mfa.WriteChallengeCookie(Response, challenge, expires, cookieOptions.Value);
            return Accepted(new MfaChallengeResponse(true, expires));
        }

        cookies.Write(Response, result.Value.Session!);
        return Ok(SessionResponse.From(result.Value.Session!));
    }

    /// <summary>Antrasis prisijungimo žingsnis: 6 skaitmenų kodas iš autentifikavimo programėlės arba atsarginis kodas.</summary>
    [HttpPost("mfa/verify")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> VerifyMfa(MfaCodeRequest request, CancellationToken ct)
    {
        if (mfa.ReadChallenge(mfa.ReadChallengeCookie(Request)) is not { } userId)
            return Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Patvirtinimo laikas baigėsi. Prisijunkite iš naujo.");

        var result = await service.VerifyMfaLoginAsync(userId, request.Code, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        mfa.ClearChallengeCookie(Response, cookieOptions.Value);
        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }

    /// <summary>MFA būsena: ar įjungta, kiek liko atsarginių kodų, ar privaloma pagal vaidmenį.</summary>
    [HttpGet("mfa")]
    [Authorize]
    [DisableRateLimiting]
    public async Task<ActionResult<MfaStatusResponse>> MfaStatus(CancellationToken ct)
    {
        var result = await service.GetMfaStatusAsync(User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>MFA nustatymo pradžia: nauja paslaptis (dar neįjungta, kol nepatvirtinta kodu).</summary>
    [HttpPost("mfa/setup")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MfaSetupResponse>> BeginMfaSetup(CancellationToken ct)
    {
        var result = await service.BeginMfaSetupAsync(User.GetUserId(), ct);
        if (!result.IsSuccess) return this.ToProblem(result);
        Response.Headers.CacheControl = "no-store";
        return Ok(result.Value);
    }

    /// <summary>Įjungia MFA patvirtinus kodu. Grąžina atsarginius kodus (rodomi tik kartą); kitos sesijos baigiamos.</summary>
    [HttpPost("mfa/enable")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MfaRecoveryCodesResponse>> EnableMfa(MfaCodeRequest request, CancellationToken ct)
    {
        var result = await service.EnableMfaAsync(User.GetUserId(), request.Code, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!.Session);
        return Ok(new MfaRecoveryCodesResponse(result.Value.RecoveryCodes, SessionResponse.From(result.Value.Session)));
    }

    /// <summary>Išjungia MFA (reikia slaptažodžio ir kodo). Visos sesijos baigiamos, šiai išduodama nauja.</summary>
    [HttpPost("mfa/disable")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SessionResponse>> DisableMfa(MfaDisableRequest request, CancellationToken ct)
    {
        var result = await service.DisableMfaAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }

    /// <summary>Nauji atsarginiai kodai (seni nebegalioja). Reikia kodo iš autentifikavimo programėlės.</summary>
    [HttpPost("mfa/recovery-codes")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MfaRecoveryCodesResponse>> RegenerateRecoveryCodes(MfaCodeRequest request, CancellationToken ct)
    {
        var result = await service.RegenerateRecoveryCodesAsync(User.GetUserId(), request.Code, ct);
        if (!result.IsSuccess) return this.ToProblem(result);
        Response.Headers.CacheControl = "no-store";
        return Ok(result.Value);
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
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken ct)
    {
        await service.ForgotPasswordAsync(request.Email, ct);
        return Accepted();
    }

    /// <summary>Nustato naują slaptažodį pagal atkūrimo žetoną ir atjungia visas sesijas.</summary>
    [HttpPost("reset-password")]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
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
        await service.GetUserAsync(User.GetUserId(), User.IsMfaAuthenticated(), ct) is { } u ? Ok(u) : Unauthorized();

    /// <summary>Profilio atnaujinimas (vardas, el. paštas).</summary>
    [HttpPut("me")]
    [Authorize]
    [DisableRateLimiting]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserResponse>> UpdateMe(UpdateProfileRequest request, CancellationToken ct)
    {
        var result = await service.UpdateProfileAsync(User.GetUserId(), request, ct);
        return result.IsSuccess
            ? Ok(result.Value!.ForSession(User.IsMfaAuthenticated(), mfaOptions.Value.RequiredForAdmins))
            : this.ToProblem(result);
    }

    /// <summary>Slaptažodžio keitimas. Kitos sesijos atjungiamos, šiai nustatomi nauji sesijos slapukai.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<SessionResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var result = await service.ChangePasswordAsync(User.GetUserId(), User.IsMfaAuthenticated(), request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Write(Response, result.Value!);
        return Ok(SessionResponse.From(result.Value!));
    }
}
