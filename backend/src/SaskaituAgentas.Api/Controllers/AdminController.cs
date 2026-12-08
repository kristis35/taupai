using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Administravimas. Prieinama tik vartotojams su <c>Admin</c> vaidmeniu (kitiems – 403).</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminController(IAdminService service) : ControllerBase
{
    /// <summary>Vartotojų sąrašas (naujausi pirmi). <paramref name="search"/> ieško pagal el. paštą ar vardą.</summary>
    [HttpGet("users")]
    public Task<AdminUserListResponse> ListUsers(
        [FromQuery] string? search, [FromQuery] int skip = 0, [FromQuery] int take = 50, CancellationToken ct = default) =>
        service.ListUsersAsync(search, skip, take, ct);

    /// <summary>Nustato vartotojo sistemos vaidmenį (<c>Customer</c> / <c>Admin</c>). Įsigalioja nuo kito žetono atnaujinimo.</summary>
    [HttpPut("users/{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserResponse>> SetRole(Guid id, UpdateUserRoleRequest request, CancellationToken ct)
    {
        var result = await service.SetRoleAsync(User.GetUserId(), id, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
