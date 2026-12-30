using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Subscriptions;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>TV ir prenumeratų analizė (NEXT-03).</summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}")]
[Produces("application/json")]
public class SubscriptionsController(ISubscriptionService service) : ControllerBase
{
    /// <summary>Išlaidos TV ir prenumeratoms, persidengimai, nenaudojamos paslaugos ir pigesni planai.</summary>
    [HttpGet("subscriptions/analysis")]
    public Task<SubscriptionAnalysisResponse> Analysis(Guid householdId, CancellationToken ct) => service.AnalyzeAsync(householdId, ct);

    /// <summary>Kaip dažnai paslauga naudojama.</summary>
    [HttpPut("contracts/{contractId:guid}/usage")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateUsage(Guid householdId, Guid contractId, UpdateUsageRequest request, CancellationToken ct)
    {
        var result = await service.UpdateUsageAsync(householdId, contractId, request.Usage, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    /// <summary>Pažymi, kad sutarties (prenumeratos) atsisakyta – įskaičiuojama į sutaupymus.</summary>
    [HttpPost("contracts/{contractId:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ContractCancellationResponse>> Cancel(
        Guid householdId, Guid contractId, CancelContractRequest request, CancellationToken ct)
    {
        var result = await service.CancelContractAsync(householdId, User.GetUserId(), contractId, request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpDelete("cancellations/{cancellationId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCancellation(Guid householdId, Guid cancellationId, CancellationToken ct) =>
        await service.DeleteCancellationAsync(householdId, cancellationId, ct) ? NoContent() : NotFound();
}
