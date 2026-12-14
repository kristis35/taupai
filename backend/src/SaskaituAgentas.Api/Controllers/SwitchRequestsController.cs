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
/// „Sutvarkyk už mane“ – teikėjo keitimo užklausos. Eiga: <c>POST preview</c> (galutinė kaina, sutaupymas, mokesčiai,
/// sąlygos ir sutikimų tekstai) → <c>POST</c> su patvirtinimu ir atskirais sutikimais → būsenos
/// <c>New → Reviewing → AwaitingCustomer → InProgress → Completed</c> (arba <c>Cancelled</c>).
/// Užklausas teikia ir atšaukia namų ūkio savininkas; nariai mato jų eigą.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[HouseholdAccess("householdId")]
[Route("api/households/{householdId:guid}/switch-requests")]
[Produces("application/json")]
public class SwitchRequestsController(ISwitchRequestService service) : ControllerBase
{
    /// <summary>Suvestinė prieš patvirtinimą pasirinktam palyginimo pasiūlymui (niekas neišsaugoma).</summary>
    [HttpPost("preview")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SwitchSummary>> Preview(Guid householdId, SwitchPreviewRequest request, CancellationToken ct)
    {
        var result = await service.PreviewAsync(householdId, request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Pateikia užklausą: išsaugo patvirtintą suvestinę ir kiekvieną sutikimą atskiru įrašu.</summary>
    [HttpPost]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SwitchRequestResponse>> Create(Guid householdId, CreateSwitchRequest request, CancellationToken ct)
    {
        var client = new ClientInfo(HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());
        var result = await service.CreateAsync(householdId, User.GetUserId(), request, client, ct);
        return result.IsSuccess
            ? CreatedAtAction(nameof(GetById), new { householdId, id = result.Value!.Id }, result.Value)
            : this.ToProblem(result);
    }

    /// <summary>Namų ūkio užklausos (naujausios pirmos); <paramref name="contractId"/> – tik vienos sutarties.</summary>
    [HttpGet]
    public Task<IReadOnlyList<SwitchRequestListItem>> List(Guid householdId, [FromQuery] Guid? contractId, CancellationToken ct) =>
        service.ListAsync(householdId, contractId, ct);

    /// <summary>Užklausa: patvirtinta suvestinė, būsenų eiga ir sutikimai.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SwitchRequestResponse>> GetById(Guid householdId, Guid id, CancellationToken ct)
    {
        var result = await service.GetAsync(householdId, id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Atšaukia užklausą (kol keitimas nepradėtas vykdyti) ir atšaukia jos sutikimus.</summary>
    [HttpPost("{id:guid}/cancel")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SwitchRequestResponse>> Cancel(Guid householdId, Guid id, CancelSwitchRequest request, CancellationToken ct)
    {
        var result = await service.CancelAsync(householdId, id, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Atsakymas vadybininkui, kai užklausa laukia kliento (<c>AwaitingCustomer</c> → <c>Reviewing</c>).</summary>
    [HttpPost("{id:guid}/reply")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SwitchRequestResponse>> Reply(Guid householdId, Guid id, SwitchReplyRequest request, CancellationToken ct)
    {
        var result = await service.ReplyAsync(householdId, id, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}

/// <summary>Keitimo užklausų tvarkymas (tik <c>Admin</c>): būsenos su komentaru klientui, vidinės pastabos, rezultatas.</summary>
[ApiController]
[Authorize(Policy = Policies.Admin)]
[Route("api/admin/switch-requests")]
[Produces("application/json")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminSwitchRequestsController(ISwitchRequestService service) : ControllerBase
{
    /// <summary>Visos užklausos: atviros pirmos (seniausios viršuje).</summary>
    [HttpGet]
    public Task<IReadOnlyList<SwitchRequestListItem>> List([FromQuery] SwitchRequestStatus? status, CancellationToken ct) =>
        service.AdminListAsync(status, ct);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminSwitchRequestResponse>> GetById(Guid id, CancellationToken ct)
    {
        var result = await service.AdminGetAsync(id, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>
    /// Keičia būseną pagal leidžiamus perėjimus. Komentaras klientui privalomas pereinant į
    /// <c>AwaitingCustomer</c> ir <c>Cancelled</c>.
    /// </summary>
    [HttpPost("{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminSwitchRequestResponse>> ChangeStatus(Guid id, AdminSwitchStatusRequest request, CancellationToken ct)
    {
        var result = await service.AdminChangeStatusAsync(id, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Vidinė pastaba užklausai (klientas nemato).</summary>
    [HttpPost("{id:guid}/notes")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminSwitchRequestResponse>> AddNote(Guid id, AdminSwitchNoteRequest request, CancellationToken ct)
    {
        var result = await service.AdminAddNoteAsync(id, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>
    /// Užbaigtos užklausos faktinis sutaupymas ir paslaugos mokestis (įvedama rankiniu būdu). Pakeitimai įrašomi į
    /// vidines pastabas.
    /// </summary>
    [HttpPut("{id:guid}/outcome")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminSwitchRequestResponse>> RecordOutcome(Guid id, AdminSwitchOutcomeRequest request, CancellationToken ct)
    {
        var result = await service.AdminRecordOutcomeAsync(id, User.GetUserId(), request, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }
}
