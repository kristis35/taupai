using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// Rekomendacijų peržiūra (tik <c>Admin</c>). Administratorius paruošia juodraštį kliento sutarčiai, jį taiso
/// (perskaičiuoja, slepia netinkamus pasiūlymus, pažymi rekomenduojamą, rašo komentarą) ir tik patvirtinęs išsiunčia –
/// iki tol klientas juodraščio nemato. Klientų pačių atlikti palyginimai matomi tik peržiūrai.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin/recommendations")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminRecommendationsController(IRecommendationService service) : ControllerBase
{
    /// <summary>Rekomendacijos: juodraščiai pirmi, tada naujausios.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AdminRecommendationListItem>> List(
        [FromQuery] RecommendationStatus? status, [FromQuery] RecommendationOrigin? origin, [FromQuery] Guid? householdId,
        CancellationToken ct) =>
        service.AdminListAsync(status, origin, householdId, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminRecommendationResponse>> GetById(Guid id, CancellationToken ct)
    {
        var result = await service.AdminGetAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Naujas juodraštis kliento sutarčiai (apskaičiuojamas iš karto, klientui nematomas).</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminRecommendationResponse>> Create(AdminCreateRecommendationRequest request, CancellationToken ct)
    {
        var result = await service.AdminCreateDraftAsync(User.GetUserId(), request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Recommendation.Id }, result.Value)
            : this.ToProblem(result);
    }

    /// <summary>Perskaičiuoja juodraštį su naujais kriterijais (pvz. pataisytu suvartojimu).</summary>
    [HttpPost("{id:guid}/recalculate")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminRecommendationResponse>> Recalculate(Guid id, CreateRecommendationRequest criteria, CancellationToken ct)
    {
        var result = await service.AdminRecalculateAsync(id, criteria, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Juodraščio taisymas: paslėpti pasiūlymai, rekomenduojamas pasiūlymas, komentaras klientui.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminRecommendationResponse>> Update(Guid id, AdminUpdateRecommendationRequest request, CancellationToken ct)
    {
        var result = await service.AdminUpdateAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Patvirtina ir išsiunčia klientui (el. laiškas namų ūkio savininkui). Pasenusį skaičiavimą reikia perskaičiuoti.</summary>
    [HttpPost("{id:guid}/send")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminRecommendationResponse>> Send(Guid id, CancellationToken ct)
    {
        var result = await service.AdminSendAsync(id, User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Ištrina neišsiųstą juodraštį.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var result = await service.AdminDeleteDraftAsync(id, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}
