using System.ComponentModel.DataAnnotations;
using SaskaituAgentas.Api.Models;

namespace SaskaituAgentas.Api.Dtos;

public record AdminUserResponse(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid HouseholdId,
    string HouseholdName,
    HouseholdRole HouseholdRole,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt)
{
    public static AdminUserResponse From(User u) => new(
        u.Id, u.Email, u.FullName, u.Role, u.HouseholdId, u.Household?.Name ?? "", u.HouseholdRole, u.LastLoginAt, u.CreatedAt);
}

public record AdminUserListResponse(IReadOnlyList<AdminUserResponse> Items, int Total);

public record UpdateUserRoleRequest([Required, EnumDataType(typeof(UserRole))] UserRole Role);
