using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record HouseholdResponse(
    Guid Id,
    string Name,
    string? City,
    int? ResidentCount,
    int RenewalReminderDays,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    public static HouseholdResponse From(Household h) =>
        new(h.Id, h.Name, h.City, h.ResidentCount, h.RenewalReminderDays, h.CreatedAt, h.UpdatedAt);
}

public record UpdateHouseholdRequest(
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [StringLength(100)] string? City,
    [Range(1, 20)] int? ResidentCount,
    /// <summary>Numatytai 30 d.</summary>
    [Range(1, 180)] int? RenewalReminderDays);

public record HouseholdMemberResponse(Guid Id, string Email, string FullName, HouseholdRole HouseholdRole, DateTimeOffset CreatedAt)
{
    public static HouseholdMemberResponse From(User u) => new(u.Id, u.Email, u.FullName, u.HouseholdRole, u.CreatedAt);
}
