using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Legal;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Duomenų subjekto teisės: duomenų kopija, paskyros ištrynimas, sutikimas su sąlygomis.</summary>
[ApiController]
[Authorize]
[Route("api/account")]
[Produces("application/json")]
public class AccountController(
    IPrivacyService service,
    ISessionCookies cookies,
    IOptions<MfaSettings> mfaOptions) : ControllerBase
{
    /// <summary>Visi jūsų ir namų ūkio duomenys JSON faile (atsisiuntimui).</summary>
    [HttpGet("export")]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var result = await service.ExportAsync(User.GetUserId(), ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        Response.Headers.CacheControl = "no-store";
        var fileName = $"saskaituagentas-duomenys-{DateTime.UtcNow:yyyy-MM-dd}.json";
        return File(System.Text.Encoding.UTF8.GetBytes(result.Value!.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true })),
            "application/json", fileName);
    }

    /// <summary>
    /// Ištrina paskyrą. Namų ūkio savininkui – visą namų ūkį su visais duomenimis ir failais. Negrįžtama.
    /// </summary>
    [HttpDelete]
    [EnableRateLimiting(RateLimitPolicies.AuthStrict)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(DeleteAccountRequest request, CancellationToken ct)
    {
        var result = await service.DeleteAccountAsync(User.GetUserId(), request, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        cookies.Clear(Response);
        return NoContent();
    }

    /// <summary>Sutikimas su dabartine paslaugų sąlygų ir privatumo politikos versija.</summary>
    [HttpPost("accept-terms")]
    public async Task<ActionResult<UserResponse>> AcceptTerms(CancellationToken ct)
    {
        var result = await service.AcceptTermsAsync(User.GetUserId(), ct);
        return result.IsSuccess
            ? Ok(result.Value!.ForSession(User.IsMfaAuthenticated(), mfaOptions.Value.RequiredForAdmins))
            : this.ToProblem(result);
    }

    /// <summary>Dabartinė sąlygų ir politikos versija (viešai).</summary>
    [HttpGet("/api/legal")]
    [AllowAnonymous]
    public ActionResult<object> Legal() => Ok(new { version = LegalDocuments.Version, draft = true });
}
