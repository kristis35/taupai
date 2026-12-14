using SaskaituAgentas.Api.Configuration;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// Namų ūkio dokumentai (sąskaitos, sutarčių kopijos). Prieiga – tik savo namų ūkio nariams; svetimas namų ūkis ar
/// dokumentas → 404. Administratoriai dokumentus mato per <c>/api/admin/documents</c>.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}/documents")]
[Produces("application/json")]
public class DocumentsController(IDocumentService service) : ControllerBase
{
    /// <summary>Viso įkėlimo užklausos riba (failas + formos laukai). Failo dydį riboja <c>Documents:MaxFileSizeBytes</c>.</summary>
    public const long UploadRequestLimit = 51 * 1024 * 1024;

    /// <summary>Namų ūkio dokumentai (naujausi pirmi).</summary>
    /// <param name="householdId">Namų ūkis.</param>
    /// <param name="contractId">Tik su šia sutartimi susieti dokumentai.</param>
    [HttpGet]
    public Task<IReadOnlyList<DocumentResponse>> GetAll(Guid householdId, [FromQuery] Guid? contractId, CancellationToken ct) =>
        service.GetByHouseholdAsync(householdId, contractId, ct);

    [HttpGet("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentResponse>> GetById(Guid householdId, Guid documentId, CancellationToken ct) =>
        await service.GetAsync(householdId, documentId, ct) is { } d ? Ok(d) : NotFound();

    /// <summary>
    /// Įkelia PDF, JPG arba PNG failą į privačią saugyklą. Tipas tikrinamas pagal failo turinį.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadRequestLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadRequestLimit)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DocumentResponse>> Upload(Guid householdId, [FromForm] UploadDocumentRequest request, CancellationToken ct)
    {
        var result = await service.UploadAsync(householdId, User.GetUserId(), request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { householdId, documentId = result.Value!.Id }, result.Value)
            : this.ToProblem(result);
    }

    /// <summary>Dokumento turinys: peržiūrai (<c>inline</c>) arba, su <c>download=true</c>, atsisiuntimui.</summary>
    [HttpGet("{documentId:guid}/content")]
    [Produces("application/pdf", "image/jpeg", "image/png", "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContent(Guid householdId, Guid documentId, [FromQuery] bool download, CancellationToken ct) =>
        await service.OpenAsync(householdId, documentId, ct) is { } content ? this.ToFileResult(content, download) : NotFound();

    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid householdId, Guid documentId, CancellationToken ct) =>
        await service.DeleteAsync(householdId, documentId, ct) ? NoContent() : NotFound();
}
