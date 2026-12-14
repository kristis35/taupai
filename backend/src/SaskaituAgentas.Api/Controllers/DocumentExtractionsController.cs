using SaskaituAgentas.Api.Configuration;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// AI duomenų ištraukimas iš dokumento (elektros, mobiliojo ryšio, interneto sąskaitų ir sutarčių): tiekėjas,
/// planas, kaina, suvartojimas, sutarties datos. Apdorojama fone – po <c>POST</c> būseną tikrinkite <c>GET</c>.
/// Ištrauktus duomenis vartotojas patvirtina arba pataiso (<c>PUT …/extraction/review</c>).
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[Produces("application/json")]
public class DocumentExtractionsController(IDocumentExtractionService service) : ControllerBase
{
    private const string Route = "api/households/{householdId:guid}/documents/{documentId:guid}/extraction";

    /// <summary>Ar AI ištraukimas įjungtas ir kokioms paslaugoms jis veikia.</summary>
    [HttpGet("api/extraction/capabilities")]
    public ExtractionCapabilitiesResponse GetCapabilities() => service.GetCapabilities();

    /// <summary>Namų ūkio dokumentų apdorojimo užduotys: būsena, klaidos, ar laukia patikros.</summary>
    [HttpGet("api/households/{householdId:guid}/extractions")]
    [HouseholdAccess("householdId")]
    public Task<IReadOnlyList<DocumentExtractionSummary>> List(Guid householdId, CancellationToken ct) =>
        service.ListAsync(householdId, ct);

    /// <summary>
    /// Ištraukimo būsena (<c>Pending</c> / <c>Processing</c> / <c>Completed</c> / <c>Failed</c>), AI rezultatas,
    /// patikimumas ir vartotojo patikros būsena.
    /// </summary>
    [HttpGet(Route)]
    [HouseholdAccess("householdId")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentExtractionResponse>> Get(Guid householdId, Guid documentId, CancellationToken ct) =>
        await service.GetAsync(householdId, documentId, ct) is { } e ? Ok(e) : NotFound();

    /// <summary>
    /// Paleidžia ištraukimą (ankstesnis rezultatas pakeičiamas). Kategorija – iš užklausos arba susietos sutarties.
    /// </summary>
    [HttpPost(Route)]
    [HouseholdAccess("householdId")]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<DocumentExtractionResponse>> Start(
        Guid householdId, Guid documentId, [FromBody] StartExtractionRequest? request, CancellationToken ct)
    {
        var result = await service.StartAsync(householdId, documentId, request ?? new StartExtractionRequest(), ct);
        return result.IsSuccess
            ? AcceptedAtAction(nameof(Get), new { householdId, documentId }, result.Value)
            : this.ToProblem(result);
    }

    /// <summary>Atšaukia eilėje laukiantį (ar pakartojimo laukiantį) apdorojimą.</summary>
    [HttpPost(Route + "/cancel")]
    [HouseholdAccess("householdId")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentExtractionResponse>> Cancel(Guid householdId, Guid documentId, CancellationToken ct)
    {
        var result = await service.CancelAsync(householdId, documentId, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>
    /// Patikra: <c>Confirm</c> – patvirtina duomenis (pakeisti laukai pažymimi kaip pataisyti), pasirinktinai
    /// atnaujina susietą sutartį (<c>applyToContract</c>); <c>Reject</c> – pažymi duomenis kaip netinkamus.
    /// </summary>
    [HttpPut(Route + "/review")]
    [HouseholdAccess("householdId")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DocumentExtractionResponse>> Review(
        Guid householdId, Guid documentId, [FromBody] ReviewExtractionRequest request, CancellationToken ct)
    {
        var result = await service.ReviewAsync(householdId, documentId, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
