using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Administravimas. Prieinama tik vartotojams su <c>Admin</c> vaidmeniu (kitiems – 403).</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminController(IAdminService service, IDocumentService documents, ILogger<AdminController> logger) : ControllerBase
{
    /// <summary>Vartotojų sąrašas (naujausi pirmi). <paramref name="search"/> ieško pagal el. paštą ar vardą.</summary>
    [HttpGet("users")]
    public Task<AdminUserListResponse> ListUsers(
        [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken ct = default) =>
        service.ListUsersAsync(search, skip, take, ct);

    /// <summary>Nustato vartotojo sistemos vaidmenį (<c>Customer</c> / <c>Admin</c>). Įsigalioja nuo kito žetono atnaujinimo.</summary>
    [HttpPut("users/{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserResponse>> SetRole(Guid id, UpdateUserRoleRequest request, CancellationToken ct)
    {
        var result = await service.SetRoleAsync(User.GetUserId(), id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>
    /// Išjungia vartotojo MFA (prarado telefoną ir atsarginius kodus) ir baigia visas jo sesijas. Savo MFA taip
    /// išjungti negalima. Veiksmas įrašomas į žurnalą.
    /// </summary>
    [HttpPost("users/{id:guid}/mfa/reset")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserResponse>> ResetMfa(Guid id, CancellationToken ct)
    {
        var result = await service.ResetMfaAsync(User.GetUserId(), id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Apžvalga: klientų, sutarčių, užklausų, rekomendacijų ir sutaupymo skaičiai.</summary>
    [HttpGet("dashboard")]
    public Task<AdminDashboardResponse> Dashboard(CancellationToken ct) => service.GetDashboardAsync(ct);

    /// <summary>Klientai (namų ūkiai), naujausi pirmi. <paramref name="search"/> – pavadinimas, miestas, nario vardas ar el. paštas.</summary>
    [HttpGet("households")]
    public Task<AdminHouseholdListResponse> ListHouseholds(
        [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken ct = default) =>
        service.ListHouseholdsAsync(search, skip, take, ct);

    /// <summary>Kliento peržiūra: nariai, sutartys, dokumentai, keitimo užklausos ir rekomendacijos. Prieiga žurnaluojama.</summary>
    [HttpGet("households/{householdId:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminHouseholdDetailResponse>> GetHousehold(Guid householdId, CancellationToken ct)
    {
        var household = await service.GetHouseholdAsync(householdId, ct);
        if (household is null) return NotFound();
        logger.LogInformation("Administratorius {AdminId} peržiūrėjo namų ūkio {HouseholdId} duomenis", User.GetUserId(), householdId);
        return household;
    }

    /// <summary>Bet kurio namų ūkio dokumentų sąrašas (pagalbai klientui).</summary>
    [HttpGet("households/{householdId:guid}/documents")]
    public Task<IReadOnlyList<DocumentResponse>> ListDocuments(Guid householdId, CancellationToken ct) =>
        documents.GetByHouseholdAsync(householdId, ct: ct);

    /// <summary>
    /// Bet kurio dokumento turinys: peržiūrai arba, su <c>download=true</c>, atsisiuntimui. Kiekviena prieiga žurnaluojama.
    /// </summary>
    [HttpGet("documents/{documentId:guid}/content")]
    [Produces("application/pdf", "image/jpeg", "image/png", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDocumentContent(Guid documentId, [FromQuery] bool download, CancellationToken ct)
    {
        var content = await documents.OpenAsync(householdId: null, documentId, ct);
        if (content is null) return NotFound();

        logger.LogInformation(
            "Administratorius {AdminId} {Action} namų ūkio {HouseholdId} dokumentą {DocumentId}",
            User.GetUserId(), download ? "atsisiuntė" : "peržiūrėjo", content.Document.HouseholdId, documentId);
        return this.ToFileResult(content, download);
    }
}
