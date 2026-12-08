using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Models;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Customer)]
[Route("api/providers")]
[Produces("application/json")]
public class ProvidersController(IProviderService service) : ControllerBase
{
    /// <summary>Teikėjų katalogas (aktyvūs). <paramref name="category"/> – tik tą paslaugą teikiantys.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ProviderResponse>> GetAll([FromQuery] ContractCategory? category, CancellationToken ct) =>
        service.GetActiveAsync(category, ct);
}
