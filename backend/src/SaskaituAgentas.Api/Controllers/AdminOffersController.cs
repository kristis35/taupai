using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Pasiūlymų katalogo administravimas: teikėjai, jų planai ir kainų versijos (tik <c>Admin</c>).</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminOffersController(IOfferCatalogService service) : ControllerBase
{
    /// <summary>Visi teikėjai (ir neaktyvūs) su planų ir sutarčių skaičiais.</summary>
    [HttpGet("providers")]
    public Task<IReadOnlyList<AdminProviderResponse>> ListProviders(CancellationToken ct) => service.GetProvidersAsync(ct);

    [HttpPost("providers")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProviderResponse>> CreateProvider(UpsertProviderRequest request, CancellationToken ct)
    {
        var result = await service.CreateProviderAsync(request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpPut("providers/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminProviderResponse>> UpdateProvider(Guid id, UpsertProviderRequest request, CancellationToken ct)
    {
        var result = await service.UpdateProviderAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Ištrina nenaudojamą teikėją (be planų ir sutarčių); naudojamą galima tik išjungti.</summary>
    [HttpDelete("providers/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteProvider(Guid id, CancellationToken ct)
    {
        var result = await service.DeleteProviderAsync(id, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }

    /// <summary>Planų sąrašas su dabartine kaina.</summary>
    [HttpGet("plans")]
    public Task<IReadOnlyList<ServicePlanResponse>> ListPlans(
        [FromQuery] ContractCategory? category, [FromQuery] Guid? providerId, CancellationToken ct) =>
        service.GetPlansAsync(category, providerId, activeOnly: false, ct);

    /// <summary>Planas su visomis kainų versijomis (naujausios pirmos).</summary>
    [HttpGet("plans/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServicePlanDetailResponse>> GetPlan(Guid id, CancellationToken ct)
    {
        var result = await service.GetPlanAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("plans")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServicePlanDetailResponse>> CreatePlan(UpsertServicePlanRequest request, CancellationToken ct)
    {
        var result = await service.CreatePlanAsync(request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetPlan), new { id = result.Value!.Plan.Id }, result.Value)
            : this.ToProblem(result);
    }

    [HttpPut("plans/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ServicePlanDetailResponse>> UpdatePlan(Guid id, UpsertServicePlanRequest request, CancellationToken ct)
    {
        var result = await service.UpdatePlanAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Ištrina planą su kainomis (išsaugoti palyginimai lieka – juose kopija).</summary>
    [HttpDelete("plans/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePlan(Guid id, CancellationToken ct) =>
        await service.DeletePlanAsync(id, ct) ? NoContent() : NotFound();

    /// <summary>Nauja plano kainos versija. Versijos negali persidengti.</summary>
    [HttpPost("plans/{planId:guid}/prices")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanPriceVersionResponse>> AddPrice(Guid planId, UpsertPlanPriceVersionRequest request, CancellationToken ct)
    {
        var result = await service.AddPriceAsync(planId, request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpPut("prices/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanPriceVersionResponse>> UpdatePrice(Guid id, UpsertPlanPriceVersionRequest request, CancellationToken ct)
    {
        var result = await service.UpdatePriceAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpDelete("prices/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePrice(Guid id, CancellationToken ct) =>
        await service.DeletePriceAsync(id, ct) ? NoContent() : NotFound();
}
