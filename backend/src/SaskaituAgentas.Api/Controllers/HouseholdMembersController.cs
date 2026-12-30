using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SaskaituAgentas.Api.Auth;
using SaskaituAgentas.Api.Configuration;
using SaskaituAgentas.Api.Dtos;
using SaskaituAgentas.Api.Services;

namespace SaskaituAgentas.Api.Controllers;

/// <summary>Namų ūkio nariai ir kvietimai (NEXT-02). Kviesti, keisti vaidmenis ir šalinti gali tik savininkas.</summary>
[ApiController]
[Authorize(Policy = Policies.Customer)]
[Route("api/households/{householdId:guid}")]
[Produces("application/json")]
public class HouseholdMembersController(IHouseholdMembersService service) : ControllerBase
{
    /// <summary>Laukiantys (nepriimti, galiojantys) kvietimai.</summary>
    [HttpGet("invitations")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    public Task<IReadOnlyList<InvitationResponse>> ListInvitations(Guid householdId, CancellationToken ct) =>
        service.ListInvitationsAsync(householdId, ct);

    /// <summary>Pakviečia asmenį el. paštu. Atsakyme – kvietimo nuoroda (galioja 7 d.).</summary>
    [HttpPost("invitations")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [EnableRateLimiting(RateLimitPolicies.Expensive)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InvitationResponse>> Invite(Guid householdId, CreateInvitationRequest request, CancellationToken ct)
    {
        var result = await service.InviteAsync(householdId, User.GetUserId(), request, ct);
        return result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : this.ToProblem(result);
    }

    [HttpDelete("invitations/{invitationId:guid}")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(Guid householdId, Guid invitationId, CancellationToken ct) =>
        await service.RevokeInvitationAsync(householdId, invitationId, ct) ? NoContent() : NotFound();

    /// <summary>Pakeičia nario vaidmenį (Owner, Member, Viewer). Turi likti bent vienas savininkas.</summary>
    [HttpPut("members/{memberId:guid}")]
    [HouseholdAccess("householdId", RequireOwner = true)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HouseholdMemberResponse>> ChangeRole(
        Guid householdId, Guid memberId, ChangeMemberRoleRequest request, CancellationToken ct)
    {
        var result = await service.ChangeRoleAsync(householdId, User.GetUserId(), memberId, request.Role, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Pašalina narį (savininkas) arba išeina pats (savo ID). Pašalintam sukuriamas naujas tuščias namų ūkis.</summary>
    [HttpDelete("members/{memberId:guid}")]
    [HouseholdAccess("householdId")]
    [AllowViewer]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Remove(Guid householdId, Guid memberId, CancellationToken ct)
    {
        var result = await service.RemoveAsync(householdId, User.GetUserId(), memberId, ct);
        return result.IsSuccess ? NoContent() : this.ToProblem(result);
    }
}

/// <summary>Kvietimo peržiūra (be prisijungimo) ir priėmimas jau turint paskyrą.</summary>
[ApiController]
[Route("api/invitations")]
[Produces("application/json")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class InvitationsController(
    IHouseholdMembersService service,
    ISessionIssuer sessions,
    ISessionCookies cookies,
    Data.AppDbContext db) : ControllerBase
{
    /// <summary>Kvietimo informacija pagal žetoną (rodoma kvietimo puslapyje prieš prisijungiant).</summary>
    [HttpPost("lookup")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InvitationLookupResponse>> Lookup(AcceptInvitationRequest request, CancellationToken ct)
    {
        var result = await service.LookupAsync(request.Token, ct);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result);
    }

    /// <summary>Prisijungęs vartotojas priima kvietimą; išduodama nauja sesija su nauju namų ūkiu.</summary>
    [HttpPost("accept")]
    [Authorize(Policy = Policies.Customer)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SessionResponse>> Accept(AcceptInvitationRequest request, CancellationToken ct)
    {
        var result = await service.AcceptAsync(User.GetUserId(), request.Token, ct);
        if (!result.IsSuccess) return this.ToProblem(result);

        var session = await sessions.IssueAsync(result.Value!, User.IsMfaAuthenticated(), ct);
        await db.SaveChangesAsync(ct);
        cookies.Write(Response, session);
        return Ok(SessionResponse.From(session));
    }
}
