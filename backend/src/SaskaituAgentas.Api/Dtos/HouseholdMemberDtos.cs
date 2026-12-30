using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record CreateInvitationRequest(
    [Required, EmailAddress, StringLength(320)] string Email,
    HouseholdRole Role = HouseholdRole.Member);

public record InvitationResponse(
    Guid Id,
    string Email,
    HouseholdRole Role,
    string InvitedByName,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    /// <summary>Kvietimo nuoroda – grąžinama tik sukūrus (galima persiųsti pačiam, jei laiškas nepasiekė).</summary>
    string? Link = null)
{
    public static InvitationResponse From(HouseholdInvitation i, string? link = null) =>
        new(i.Id, i.Email, i.Role, i.InvitedByName, i.CreatedAt, i.ExpiresAt, link);
}

/// <summary>Viešai (be prisijungimo) rodoma kvietimo informacija pagal žetoną.</summary>
public record InvitationLookupResponse(
    string HouseholdName,
    string InvitedByName,
    string Email,
    HouseholdRole Role,
    DateTimeOffset ExpiresAt,
    /// <summary>Su šiuo el. paštu jau yra paskyra – reikia prisijungti ir priimti.</summary>
    bool AccountExists);

public record AcceptInvitationRequest([Required, StringLength(200, MinimumLength = 10)] string Token);

public record ChangeMemberRoleRequest([Required] HouseholdRole Role);
