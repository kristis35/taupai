using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.PriceSources;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Automatinis kainoraščių gavimas (NEXT-04): šaltiniai, nuskaitymai, kainų pokyčių pasiūlymai (tik <c>Admin</c>).</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin/price-sources")]
[Produces("application/json")]
public class AdminPriceSourcesController(IPriceImportService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PriceSourceResponse>> List(CancellationToken ct) => service.ListSourcesAsync(ct);

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PriceSourceResponse>> Create(UpsertPriceSourceRequest request, CancellationToken ct)
    {
        var result = await service.CreateSourceAsync(request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PriceSourceResponse>> Update(Guid id, UpsertPriceSourceRequest request, CancellationToken ct)
    {
        var result = await service.UpdateSourceAsync(id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) => await service.DeleteSourceAsync(id, ct) ? NoContent() : NotFound();

    [HttpGet("{id:guid}/runs")]
    public Task<IReadOnlyList<PriceImportRunResponse>> Runs(Guid id, CancellationToken ct) => service.ListRunsAsync(id, ct);

    /// <summary>Nuskaito šaltinį dabar (nelaukiant grafiko).</summary>
    [HttpPost("{id:guid}/run")]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    public async Task<ActionResult<PriceImportRunResponse>> Run(Guid id, CancellationToken ct)
    {
        var result = await service.RunAsync(id, User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpGet("proposals")]
    public Task<IReadOnlyList<PriceProposalResponse>> Proposals([FromQuery] PriceProposalStatus? status, CancellationToken ct) =>
        service.ListProposalsAsync(status, ct);

    [HttpPost("proposals/{id:guid}/apply")]
    public async Task<ActionResult<PriceProposalResponse>> Apply(Guid id, CancellationToken ct)
    {
        var result = await service.ApplyProposalAsync(id, User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost("proposals/{id:guid}/reject")]
    public async Task<ActionResult<PriceProposalResponse>> Reject(Guid id, CancellationToken ct)
    {
        var result = await service.RejectProposalAsync(id, User.GetUserId(), ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>LT elektros biržos mėnesių vidurkiai (iš ENTSO-E).</summary>
    [HttpGet("market-prices")]
    public Task<IReadOnlyList<MarketPriceResponse>> MarketPrices(CancellationToken ct) => service.ListMarketPricesAsync(ct);
}
