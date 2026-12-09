using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}/contracts")]
[Produces("application/json")]
public class ContractsController(IContractService service) : ControllerBase
{
    /// <summary>Namų ūkio sutarčių sąrašas.</summary>
    /// <param name="householdId">Namų ūkis.</param>
    /// <param name="category">Tik šios kategorijos sutartys.</param>
    /// <param name="search">Ieško teikėjo pavadinime, plane ir sutarties numeryje.</param>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ContractResponse>>> GetAll(
        Guid householdId, [FromQuery] ContractCategory? category, [FromQuery] string? search, CancellationToken ct)
    {
        var result = await service.GetByHouseholdAsync(householdId, category, search, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Mėnesinių išlaidų suvestinė: sumos, kategorijos, 12 mėn. prognozė ir besibaigiančios nuolaidos.</summary>
    [HttpGet("summary")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseSummaryResponse>> GetSummary(Guid householdId, CancellationToken ct)
    {
        var result = await service.GetSummaryAsync(householdId, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Detali sutarties peržiūra su teikėju ir dokumentais.</summary>
    [HttpGet("{contractId:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractDetailResponse>> GetById(Guid householdId, Guid contractId, CancellationToken ct)
    {
        var result = await service.GetDetailAsync(householdId, contractId, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractResponse>> Create(Guid householdId, UpsertContractRequest request, CancellationToken ct)
    {
        var result = await service.CreateAsync(householdId, request, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { householdId, contractId = result.Value!.Id }, result.Value)
            : this.ToProblem(result);
    }

    [HttpPut("{contractId:guid}")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ContractResponse>> Update(Guid householdId, Guid contractId, UpsertContractRequest request, CancellationToken ct)
    {
        var result = await service.UpdateAsync(householdId, contractId, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    [HttpDelete("{contractId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid householdId, Guid contractId, CancellationToken ct) =>
        await service.DeleteAsync(householdId, contractId, ct) ? NoContent() : NotFound();
}
