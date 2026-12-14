using SaskaituAgentas.Api.Configuration;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>
/// Pigesnių pasiūlymų rekomendacijos sutarčiai: tinkamų katalogo pasiūlymų 12 mėn. kainos palyginimas su dabartine
/// sutartimi. Kiekvienas skaičiavimas išsaugomas su prielaidomis.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}/contracts/{contractId:guid}/recommendations")]
[Produces("application/json")]
public class RecommendationsController(IRecommendationService service) : ControllerBase
{
    /// <summary>Apskaičiuoja ir išsaugo naują palyginimą pagal kriterijus.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecommendationResponse>> Create(
        Guid householdId, Guid contractId, CreateRecommendationRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(householdId, contractId, User.GetUserId(), request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { householdId, contractId, id = result.Value!.Id }, result.Value)
            : this.ToProblem(result);
    }

    /// <summary>Ankstesni sutarties palyginimai (naujausi pirmi, iki 20).</summary>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RecommendationSummaryResponse>>> List(Guid householdId, Guid contractId, CancellationToken ct)
    {
        var result = await service.ListAsync(householdId, contractId, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Išsaugotas palyginimas – toks, koks buvo apskaičiuotas (kriterijai, prielaidos, pasiūlymai).</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RecommendationResponse>> GetById(Guid householdId, Guid contractId, Guid id, CancellationToken ct)
    {
        var result = await service.GetAsync(householdId, contractId, id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

/// <summary>Aktyvūs katalogo pasiūlymai su dabartine kaina (peržiūrai be palyginimo).</summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[Route("api/offers")]
[Produces("application/json")]
public class OffersController(IOfferCatalogService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ServicePlanResponse>> GetAll([FromQuery] ContractCategory? category, CancellationToken ct) =>
        service.GetPlansAsync(category, null, activeOnly: true, ct);
}
