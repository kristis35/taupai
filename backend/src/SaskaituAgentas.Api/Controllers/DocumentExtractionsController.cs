using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// AI duomenų ištraukimas iš dokumento (elektros, mobiliojo ryšio, interneto sąskaitų ir sutarčių): tiekėjas,
/// planas, kaina, suvartojimas, sutarties datos. Apdorojama fone – po <c>POST</c> būseną tikrinkite <c>GET</c>.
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

    /// <summary>Ištraukimo būsena (<c>Pending</c> / <c>Processing</c> / <c>Completed</c> / <c>Failed</c>) ir rezultatas.</summary>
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
}
